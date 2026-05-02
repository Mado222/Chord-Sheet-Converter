#pragma once
#include "config/DeviceConfig.h"
class OtaManager{ public: bool start(const DeviceConfig& cfg); bool isUpdating() const {return m_updating;} private: bool m_updating{false};};
