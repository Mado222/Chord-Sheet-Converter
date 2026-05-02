# CAN_IO_Wanddose (ESP-IDF, ESP32-S3)

Robustes Grundgerüst für einen CAN-I/O-Knoten auf Waveshare ESP32-S3-Zero mit TJA1051T/3.

## Voraussetzungen
- ESP-IDF installiert
- Ziel: `esp32s3`

## Build
```bash
idf.py set-target esp32s3
idf.py build
```

## Flash
```bash
idf.py flash monitor
```

## Pinning laut Schaltplan
### CAN
- GPIO7 -> TJA1051 TXD
- GPIO6 <- TJA1051 RXD
- 5V -> TJA1051 VCC
- 3V3 -> TJA1051 VIO
- GND gemeinsam
- S-Pin des TJA1051 nach GND oder optional später GPIO

### PS-Ausgänge
PS1 GPIO8, PS2 GPIO9, PS3 GPIO10, PS4 GPIO11, PS5 GPIO4, PS6 GPIO3, PS7 GPIO2, PS8 GPIO5

### PA-Eingänge
PA5 GPIO1, PA6 GPIO13, PA7 GPIO12

## Sicherheits-/Hardwarehinweise
- PA*-Pins sind **reine Eingänge** und werden nie als Outputs konfiguriert.
- PS-Ausgänge werden beim Boot in einen sicheren Zustand gesetzt und erst nach valider Konfiguration freigegeben.
- **GPIO3 (PS6) ist auf ESP32-S3 ein sensibler Pin (Strapping/Sonderfunktion) und stellt ein Hardware-Risiko dar.**

## OTA-Konzept
- Manifest via HTTP/HTTPS (kein SMB-Mount auf ESP32).
- Zyklische Prüfung gemäß `otaCheckIntervalSeconds` (Default 3600s).
- HTTPS-Zertifikatsprüfung ist für den ersten Wurf als TODO gekennzeichnet.

Beispiel-Manifest: `examples/manifest.json`

## Beispiel Firmware-Verzeichnis auf HTTP-Server
- `/firmware/can_io_wanddose/manifest.json`
- `/firmware/can_io_wanddose/CAN_IO_Wanddose_1.0.3.bin`

## Partitionsannahme
`partitions.csv` nimmt ausreichend Flash für OTA-0/OTA-1 an. Falls das konkrete Board-Flash abweicht, Größen/Offsets anpassen.
