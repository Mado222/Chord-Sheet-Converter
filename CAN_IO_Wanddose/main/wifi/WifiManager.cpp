#include "wifi/WifiManager.h"
#include <cstring>
bool WifiManager::start(const DeviceConfig& cfg){ if(std::strlen(cfg.wifiSsid)==0){m_status=WifiStatus::disabled; return true;} m_status=WifiStatus::connecting; m_status=WifiStatus::disconnected; return true; }
