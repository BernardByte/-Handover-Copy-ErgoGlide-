#pragma once

#include <Arduino.h>

// BMI160 accel + gyro over I2C. Prints raw values as "I,ax,ay,az,gx,gy,gz".
class Imu {
public:
  // Returns false if the chip doesn't respond
  bool begin(uint8_t address);
  void report(Print& link);

private:
  void writeRegister(uint8_t reg, uint8_t value);
  bool readRegisters(uint8_t reg, uint8_t* out, uint8_t count);

  uint8_t address_ = 0;  // 0x68 or 0x69
  bool    ready_   = false;
};