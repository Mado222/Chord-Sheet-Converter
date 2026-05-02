#include "ota/OtaManager.h"
#include <cstring>
bool OtaManager::start(const DeviceConfig& cfg){ if(std::strlen(cfg.otaManifestUrl)==0) return true; /* TODO HTTP(S) manifest fetch, parse, compare build, SHA256 verify, rollback-safe OTA */ return true; }
