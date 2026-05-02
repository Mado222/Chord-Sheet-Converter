#pragma once
#include "config/DeviceConfig.h"
enum class WifiStatus { disabled, disconnected, connecting, connected, failed };
class WifiManager{ public: bool start(const DeviceConfig& cfg); WifiStatus status() const {return m_status;} private: WifiStatus m_status{WifiStatus::disabled};};
