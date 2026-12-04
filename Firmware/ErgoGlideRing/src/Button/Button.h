#pragma once

#include <Arduino.h>

// Debounced push button between a pin and GND. Prints "P,0" or "P,1".
class Button {
public:
  void begin(uint8_t pin);
  void report(Print& link);

private:
  static const uint8_t SettleMs = 20;

  uint8_t  pin_       = 0;
  bool     reading_   = false;  // raw state
  bool     held_      = false;  // debounced state
  uint32_t changedMs_ = 0;
};