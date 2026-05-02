#pragma once
#include <array>
#include <cstdint>
#include "driver/gpio.h"
#include "io/Debouncer.h"
#include "config/DeviceConfig.h"

class DigitalIo {
public:
    bool initSafe();
    bool applyConfig(const DeviceConfig &cfg);
    void releaseOutputs();
    uint8_t readPaInputBitmap();
    uint8_t getPsOutputBitmap() const { return m_psBitmap; }
    void setPsOutputBitmap(uint8_t mask, uint8_t values);
    uint16_t getChannelState() const;
    uint8_t pollInputChanges(uint32_t nowMs);
private:
    bool m_outputsEnabled{false};
    uint8_t m_psBitmap{0};
    uint8_t m_lastPaBitmap{0};
    DeviceConfig m_cfg{};
    std::array<Debouncer,3> m_debouncers{{Debouncer(30),Debouncer(30),Debouncer(30)}};
};
