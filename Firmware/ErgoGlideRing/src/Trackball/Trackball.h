#pragma once

#include <Arduino.h>

// PMW3360 optical sensor under the ball, on SPI. Prints "B,dx,dy".
class Trackball {
public:
  // Resets the sensor, uploads its SROM and sets the CPI. Returns false if it doesn't respond
  bool begin(uint8_t chipSelectPin, uint16_t cpi);
  void report(Print& link);

private:
  void beginAccess();
  void endAccess();
  uint8_t readRegister(uint8_t reg);
  void writeRegister(uint8_t reg, uint8_t value);
  void uploadSensorFirmware();

  uint8_t selectPin_ = 0;  // active low
  bool    ready_     = false;
  bool    inBurst_   = false;
};