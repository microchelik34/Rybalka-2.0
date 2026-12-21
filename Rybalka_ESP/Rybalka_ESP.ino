#include <Wire.h>
#include <math.h>

// ================= ПИНЫ ПОДКЛЮЧЕНИЯ =================
const uint8_t MPU_ADDR = 0x68;
const int SDA_PIN = 4;              // MPU6050 SDA
const int SCL_PIN = 5;              // MPU6050 SCL
const int BTN_PIN = 6;              // Кнопка-микрик (NO -> GPIO 6, C -> GND)
const int POT_PIN = 1;             // Потенциометр (ползунок -> GPIO 1)

// ================= ФИЛЬТРАЦИЯ И ЧАСТОТА =================
const float GYRO_LSB = 131.0f;      // ±250 °/с
const float ACC_LSB  = 16384.0f;    // ±2 g
const float ALPHA    = 0.98f;       // Complementary filter
const float GYRO_DEADZONE = 0.8f;   // Подавление мелкой дрожи в покое (°/с)
const uint32_t PERIOD_US = 10000;   // 100 Гц

float gxOff = 0, gyOff = 0, gzOff = 0;
float roll = 0, pitch = 0, yaw = 0;
float potFiltered = 0.0f;
uint32_t tPrev = 0;

void writeReg(uint8_t reg, uint8_t val) {
  Wire.beginTransmission(MPU_ADDR);
  Wire.write(reg);
  Wire.write(val);
  Wire.endTransmission();
}

bool readMPU(float &ax, float &ay, float &az, float &gx, float &gy, float &gz) {
  Wire.beginTransmission(MPU_ADDR);
  Wire.write(0x3B);
  if (Wire.endTransmission(false) != 0) return false;
  if (Wire.requestFrom(MPU_ADDR, (uint8_t)14, (uint8_t)1) != 14) return false;

  uint8_t b[14];
  for (int i = 0; i < 14; i++) b[i] = Wire.read();

  int16_t rax = (int16_t)((b[0]  << 8) | b[1]);
  int16_t ray = (int16_t)((b[2]  << 8) | b[3]);
  int16_t raz = (int16_t)((b[4]  << 8) | b[5]);
  int16_t rgx = (int16_t)((b[8]  << 8) | b[9]);
  int16_t rgy = (int16_t)((b[10] << 8) | b[11]);
  int16_t rgz = (int16_t)((b[12] << 8) | b[13]);

  ax = rax / ACC_LSB;  ay = ray / ACC_LSB;  az = raz / ACC_LSB;
  gx = rgx / GYRO_LSB; gy = rgy / GYRO_LSB; gz = rgz / GYRO_LSB;
  return true;
}

float readPotAveraged() {
  uint32_t sum = 0;
  for (int i = 0; i < 16; i++) {
    sum += analogRead(POT_PIN);
  }
  return (sum / 16.0f) / 4095.0f;
}

void setup() {
  Serial.begin(115200);
  delay(1500);

  pinMode(BTN_PIN, INPUT_PULLUP);
  analogReadResolution(12);

  Wire.begin(SDA_PIN, SCL_PIN);
  Wire.setClock(400000);

  writeReg(0x6B, 0x00); // Выход из сна
  delay(100);
  writeReg(0x1A, 0x04); // Аппаратный фильтр DLPF ~21 Гц (убирает дребезг)
  writeReg(0x1B, 0x00); // Гироскоп ±250 °/с
  writeReg(0x1C, 0x00); // Акселерометр ±2 g
  writeReg(0x19, 0x07);

  // Автокалибровка в покое (~2 сек)
  float ax, ay, az, gx, gy, gz;
  double sx = 0, sy = 0, sz = 0;
  int n = 0;
  for (int i = 0; i < 600; i++) {
    if (readMPU(ax, ay, az, gx, gy, gz)) {
      sx += gx; sy += gy; sz += gz; n++;
    }
    delay(3);
  }
  if (n > 0) { gxOff = sx / n; gyOff = sy / n; gzOff = sz / n; }

  if (readMPU(ax, ay, az, gx, gy, gz)) {
    roll  = atan2f(ay, az) * RAD_TO_DEG;
    pitch = atan2f(-ax, sqrtf(ay * ay + az * az)) * RAD_TO_DEG;
  }
  yaw = 0.0f;
  potFiltered = readPotAveraged();
  tPrev = micros();
}

void loop() {
  uint32_t now = micros();
  if (now - tPrev < PERIOD_US) return;
  float dt = (now - tPrev) * 1e-6f;
  tPrev = now;

  float ax, ay, az, gx, gy, gz;
  if (!readMPU(ax, ay, az, gx, gy, gz)) return;

  gx -= gxOff;
  gy -= gyOff;
  gz -= gzOff;

  if (fabsf(gx) < GYRO_DEADZONE) gx = 0.0f;
  if (fabsf(gy) < GYRO_DEADZONE) gy = 0.0f;
  if (fabsf(gz) < GYRO_DEADZONE) gz = 0.0f;

  float rollAcc  = atan2f(ay, az) * RAD_TO_DEG;
  float pitchAcc = atan2f(-ax, sqrtf(ay * ay + az * az)) * RAD_TO_DEG;

  roll  = ALPHA * (roll  + gx * dt) + (1.0f - ALPHA) * rollAcc;
  pitch = ALPHA * (pitch + gy * dt) + (1.0f - ALPHA) * pitchAcc;
  yaw  += gz * dt;

  int btnPressed = (digitalRead(BTN_PIN) == LOW) ? 1 : 0;

  float potRaw = readPotAveraged();
  if (fabsf(potRaw - potFiltered) > 0.008f) {
    potFiltered = potFiltered * 0.8f + potRaw * 0.2f;
  }

  Serial.printf("ROD:%.2f,%.2f,%.2f,%d,%.3f\n", roll, pitch, yaw, btnPressed, potFiltered);
}
