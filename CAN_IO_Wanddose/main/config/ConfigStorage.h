#pragma once
#include "config/DeviceConfig.h"
class ConfigStorage {
public:
    bool load(DeviceConfig &cfg);
    bool save(const DeviceConfig &cfg);
    void loadDefaults(DeviceConfig &cfg);
    bool validate(const DeviceConfig &cfg) const;
    bool factoryReset(DeviceConfig &cfg);
};
