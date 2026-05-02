#pragma once
#include "can/CanFrame.h"
#include <functional>
class CanBus {
public:
    using RxCallback = std::function<void(const CanFrame&)>;
    bool init(uint32_t bitrate);
    bool start();
    void stop();
    bool send(const CanFrame &f);
    void setRxCallback(RxCallback cb){m_cb=cb;}
    bool isBusOff() const { return m_busOff; }
private:
    RxCallback m_cb{};
    bool m_busOff{false};
};
