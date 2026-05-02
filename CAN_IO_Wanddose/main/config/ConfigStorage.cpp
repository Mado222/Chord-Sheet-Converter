#include "config/ConfigStorage.h"
#include "nvs.h"
#include "nvs_flash.h"
#include "esp_log.h"
#include <cstring>
static const char* TAG="ConfigStorage";
bool ConfigStorage::validate(const DeviceConfig &cfg) const { if(cfg.nodeId<1||cfg.nodeId>127) return false; if(cfg.canBitrate!=125000&&cfg.canBitrate!=250000&&cfg.canBitrate!=500000) return false; if(cfg.otaCheckIntervalSeconds<300) return false; return true; }
void ConfigStorage::loadDefaults(DeviceConfig &cfg){ cfg=DeviceConfig{}; }
bool ConfigStorage::save(const DeviceConfig &cfg){ nvs_handle_t h; if(nvs_open("cfg",NVS_READWRITE,&h)!=ESP_OK) return false; esp_err_t e=nvs_set_blob(h,"dev",&cfg,sizeof(cfg)); if(e==ESP_OK) e=nvs_commit(h); nvs_close(h); return e==ESP_OK; }
bool ConfigStorage::load(DeviceConfig &cfg){ nvs_handle_t h; size_t sz=sizeof(cfg); if(nvs_open("cfg",NVS_READWRITE,&h)!=ESP_OK){ESP_LOGE(TAG,"nvs_open failed"); return false;} esp_err_t e=nvs_get_blob(h,"dev",&cfg,&sz); nvs_close(h); if(e!=ESP_OK||sz!=sizeof(cfg)||!validate(cfg)){ ESP_LOGW(TAG,"invalid cfg, loading defaults"); loadDefaults(cfg); save(cfg); return false;} return true; }
bool ConfigStorage::factoryReset(DeviceConfig &cfg){ loadDefaults(cfg); return save(cfg);} 
