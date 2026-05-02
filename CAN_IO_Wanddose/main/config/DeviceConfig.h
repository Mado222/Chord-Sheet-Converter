#pragma once
#include <array>
#include <cstdint>

struct DeviceConfig {
    uint32_t magic{0x43414E49};
    uint16_t configVersion{1};
    uint8_t nodeId{1};
    uint32_t canBitrate{250000};
    std::array<uint8_t,3> paPullMode{}; //0 none,1up,2down
    std::array<bool,3> paInvert{};
    std::array<bool,8> psInvert{};
    uint8_t psOutputSafeStateBitmap{0};
    uint8_t psOutputInitialStateBitmap{0};
    char wifiSsid[33]{};
    char wifiPassword[65]{};
    char otaManifestUrl[128]{};
    uint32_t otaCheckIntervalSeconds{3600};
    char firmwareChannel[16]{"stable"};
    char hwRevision[8]{"R01"};
};
