// ErgoGlide ring firmware (Arduino Micro).
// Sends one text line per sensor every 10 ms over USB and Bluetooth (RN42).

#include <SoftwareSerial.h>

#include "src/Button/Button.h"
#include "src/Imu/Imu.h"
#include "src/Trackball/Trackball.h"

// ===== Settings =====

const uint8_t  ButtonPin      = 8;       // button to GND
const uint8_t  BallSelectPin  = 17;      // SS on the board
const uint16_t BallCpi        = 400;     // same as the original ring firmware
const uint8_t  ImuAddress     = 0x69;    // I2C on pins 2/3
const uint8_t  BluetoothRx    = 11;      // RN42 TX
const uint8_t  BluetoothTx    = 10;      // RN42 RX
const long     BluetoothBaud  = 115200;
const uint16_t SamplePeriodMs = 10;      // 100 Hz

// ===== Output =====

SoftwareSerial rn42(BluetoothRx, BluetoothTx);

// Writes to USB and Bluetooth at the same time, so either can be used without re-uploading
class BothLinks : public Print {
public:
  size_t write(uint8_t b) override {
    // Skip USB when no cable is attached, otherwise each write blocks for 250 ms
    if (USBSTA & _BV(VBUS)) Serial.write(b);
    return rn42.write(b);
  }
};

Trackball ball;
Imu imu;
Button button;
BothLinks link;

uint32_t lastSampleMs = 0;

// ===== Main =====

void setup() {
  Serial.begin(115200);  // baud is ignored on native USB
  rn42.begin(BluetoothBaud);
  ball.begin(BallSelectPin, BallCpi);
  imu.begin(ImuAddress);
  button.begin(ButtonPin);
  lastSampleMs = millis();
}

void loop() {
  if (millis() - lastSampleMs < SamplePeriodMs) return;
  lastSampleMs += SamplePeriodMs;

  ball.report(link);
  imu.report(link);
  button.report(link);
}