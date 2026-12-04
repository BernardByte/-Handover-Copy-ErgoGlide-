#include "Button.h"

void Button::begin(uint8_t pin) {
  pin_ = pin;
  pinMode(pin_, INPUT_PULLUP);
}

void Button::report(Print& link) {
  const bool pressed = digitalRead(pin_) == LOW;
  if (pressed != reading_) {
    reading_ = pressed;
    changedMs_ = millis();
  }
  if (millis() - changedMs_ >= SettleMs) held_ = reading_;

  link.print(F("P,"));
  link.println(held_ ? 1 : 0);
}
