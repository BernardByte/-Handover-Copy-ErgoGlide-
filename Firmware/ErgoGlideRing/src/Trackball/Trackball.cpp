#include "Trackball.h"

#include <SPI.h>

#include "Srom0x04.h"

namespace {
  const SPISettings Bus(8000000, MSBFIRST, SPI_MODE3);  // same clock as the original firmware

  const uint8_t WriteFlag = 0x80;

  const uint8_t ProductId        = 0x00;
  const uint8_t Motion           = 0x02;
  const uint8_t DeltaYHigh       = 0x06;
  const uint8_t Config1          = 0x0F;  // CPI
  const uint8_t Config2          = 0x10;  // rest mode
  const uint8_t SromEnable       = 0x13;
  const uint8_t SromId           = 0x2A;
  const uint8_t PowerUpReset     = 0x3A;
  const uint8_t Shutdown         = 0x3B;
  const uint8_t InverseProductId = 0x3F;
  const uint8_t MotionBurst      = 0x50;
  const uint8_t SromLoadBurst    = 0x62;

  const uint8_t ExpectedProductId = 0x42;  // PMW3360
  const uint8_t ExpectedSromId    = 0x04;  // Srom0x04.h
  const uint8_t MotionFlag        = 0x80;
  const uint8_t LiftFlag          = 0x08;
  const uint8_t BurstFaultMask    = 0x07;
}

bool Trackball::begin(uint8_t chipSelectPin, uint16_t cpi) {
  selectPin_ = chipSelectPin;
  pinMode(selectPin_, OUTPUT);
  digitalWrite(selectPin_, HIGH);
  SPI.begin();

  writeRegister(Shutdown, 0xB6);
  delay(300);
  writeRegister(PowerUpReset, 0x5A);
  delay(50);

  // Datasheet: read 0x02-0x06 once after reset
  for (uint8_t reg = Motion; reg <= DeltaYHigh; reg++) readRegister(reg);

  uploadSensorFirmware();
  delay(10);
  writeRegister(Config1, cpi / 100 - 1);

  ready_ = readRegister(ProductId) == ExpectedProductId
        && readRegister(InverseProductId) == (uint8_t)~ExpectedProductId
        && readRegister(SromId) == ExpectedSromId;  // product ID alone passes even if the upload failed
  return ready_;
}

void Trackball::report(Print& link) {
  if (!ready_) {
    link.println(F("B,no sensor"));  // ignored by the app, readable in a serial monitor
    return;
  }

  if (!inBurst_) {
    writeRegister(MotionBurst, 0);  // any value starts burst mode
    inBurst_ = true;
  }

  uint8_t burst[12] = {};  // motion, observation, dx L/H, dy L/H, ...
  beginAccess();
  SPI.transfer(MotionBurst);
  delayMicroseconds(35);  // tSRAD_MOTBR
  SPI.transfer(burst, sizeof burst);
  endAccess();

  if (burst[0] & BurstFaultMask) inBurst_ = false;

  const bool moved = (burst[0] & MotionFlag) && !(burst[0] & LiftFlag);
  link.print(F("B,"));
  link.print(moved ? (int16_t)(burst[3] << 8 | burst[2]) : 0);
  link.print(',');
  link.println(moved ? (int16_t)(burst[5] << 8 | burst[4]) : 0);
}

// On the Micro, pin 17 is also the RX LED, which the USB interrupt toggles.
// So interrupts are off during an access, and CS is pulsed high first in case it was left low.
void Trackball::beginAccess() {
  noInterrupts();
  SPI.beginTransaction(Bus);
  digitalWrite(selectPin_, HIGH);
  delayMicroseconds(2);
  digitalWrite(selectPin_, LOW);
}

void Trackball::endAccess() {
  digitalWrite(selectPin_, HIGH);
  SPI.endTransaction();
  interrupts();
}

uint8_t Trackball::readRegister(uint8_t reg) {
  beginAccess();
  SPI.transfer(reg);
  delayMicroseconds(160);  // tSRAD
  const uint8_t value = SPI.transfer(0);
  delayMicroseconds(1);
  endAccess();
  delayMicroseconds(20);  // tSRR
  return value;
}

void Trackball::writeRegister(uint8_t reg, uint8_t value) {
  beginAccess();
  SPI.transfer(reg | WriteFlag);
  SPI.transfer(value);
  delayMicroseconds(35);  // tSCLK-NCS
  endAccess();
  delayMicroseconds(180);  // tSWW/tSWR
}

void Trackball::uploadSensorFirmware() {
  writeRegister(Config2, 0x00);  // rest mode off for the upload
  writeRegister(SromEnable, 0x1D);
  delay(10);
  writeRegister(SromEnable, 0x18);

  beginAccess();
  SPI.transfer(SromLoadBurst | WriteFlag);
  delayMicroseconds(15);
  for (uint16_t i = 0; i < firmware_length; i++) {
    SPI.transfer(pgm_read_byte(firmware_data + i));
    delayMicroseconds(20);
  }
  endAccess();
  delayMicroseconds(200);  // upload sometimes fails without this

  readRegister(SromId);  // has to be the first access after the upload
  writeRegister(Config2, 0x00);
}
