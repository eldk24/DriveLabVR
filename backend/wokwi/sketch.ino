// DriveLab VR - Sensor IoT de pulso del conductor (ESP32 en Wokwi)
// Un potenciómetro simula el sensor de pulso (50-180 bpm) y un LED se enciende si pasa de 140 bpm.
// Publica en el broker público HiveMQ; la API lo lee si MQTT_BROKER=broker.hivemq.com
#include <WiFi.h>
#include <PubSubClient.h>

const char* WIFI_SSID = "Wokwi-GUEST";
const char* WIFI_PASS = "";
const char* BROKER = "broker.hivemq.com";
const int PIN_SENSOR = 34;
const int PIN_LED = 2;

WiFiClient red;
PubSubClient mqtt(red);

void conectar() {
  while (!mqtt.connected()) {
    String id = "drivelab-esp32-" + String(random(9999));
    if (mqtt.connect(id.c_str())) Serial.println("MQTT conectado");
    else delay(1000);
  }
}

void setup() {
  Serial.begin(115200);
  pinMode(PIN_LED, OUTPUT);
  WiFi.begin(WIFI_SSID, WIFI_PASS);
  while (WiFi.status() != WL_CONNECTED) delay(200);
  mqtt.setServer(BROKER, 1883);
}

void loop() {
  if (!mqtt.connected()) conectar();
  mqtt.loop();
  int bpm = map(analogRead(PIN_SENSOR), 0, 4095, 50, 180);
  digitalWrite(PIN_LED, bpm > 140 ? HIGH : LOW);
  String json = "{\"bpm\":" + String(bpm) + ",\"sensor\":\"esp32-wokwi\"}";
  mqtt.publish("drivelab/piloto/pulso", json.c_str());
  Serial.println(json);
  delay(1000);
}
