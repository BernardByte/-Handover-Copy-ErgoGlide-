#include "Imu.h"

#include <Wire.h>

namespace {
  const uint8_t ChipId      = 0x00;
  const uint8_t GyroData    = 0x0C;  // gyro xyz, then accel xyz, LSB first
  const uint8_t AccelConfig = 0x40;
  const uint8_t AccelRange  = 0x41;
  const uint8_t Command     = 0x7E;

  const uint8_t  ExpectedChipId  = 0xD1;  // BMI160
  const uint8_t  AccelNormalMode = 0x11;
  const uint8_t  GyroNormalMode  = 0x15;
  const uint8_t  Accel200Hz      = 0x29;  // faster than the 100 Hz loop
  const uint8_t  AccelPlusMinus4 = 0x05;  // 8192 LSB/g, +-2 g clips on hard taps
  const uint16_t BusTimeoutUs    = 3000;  // don't hang the loop if the bus gets stuck
}

bool Imu::begin(uint8_t address) {
  address_ = address;
  Wire.begin();
  Wire.setWireTimeout(BusTimeoutUs, true);

  uint8_t id = 0;
  ready_ = readRegisters(ChipId, &id, 1) && id == ExpectedChipId;
  if (!ready_) return false;

  writeRegister(Command, AccelNormalMode);
  delay(10);
  writeRegister(Command, GyroNormalMode);
  delay(100);  // gyro start-up
  writeRegister(AccelConfig, Accel200Hz);
  writeRegister(AccelRange, AccelPlusMinus4);
  return true;
}

void Imu::report(Print& link) {
  uint8_t raw[12];
  if (!ready_ || !readRegisters(GyroData, raw, sizeof raw)) {
    link.println(F("I,no sensor"));  // ignored by the app, readable in a serial monitor
    return;
  }

  link.print(F("I,"));
  for (uint8_t i = 0; i < 6; i++) {
    const uint8_t at = (i + 3) % 6 * 2;  // chip has gyro first, line has accel first
    link.print((int16_t)(raw[at + 1] << 8 | raw[at]));
    if (i < 5) link.print(',');
  }
  link.println();
}

void Imu::writeRegister(uint8_t reg, uint8_t value) {
  Wire.beginTransmission(address_);
  Wire.write(reg);
  Wire.write(value);
  Wire.endTransmission();
  delay(2);
}

bool Imu::readRegisters(uint8_t reg, uint8_t* out, uint8_t count) {
  Wire.beginTransmission(address_);
  Wire.write(reg);
  if (Wire.endTransmission() != 0 || Wire.requestFrom(address_, count) != count) return false;
  for (uint8_t i = 0; i < count; i++) out[i] = Wire.read();
  return true;
}
