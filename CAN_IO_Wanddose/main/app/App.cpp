#include "app/App.h"
#include "config/ConfigStorage.h"
#include "io/DigitalIo.h"
#include "can/CanBus.h"
#include "can/CanProtocol.h"
#include "wifi/WifiManager.h"
#include "ota/OtaManager.h"
#include "diagnostics/WatchdogManager.h"
#include "esp_log.h"
#include "nvs_flash.h"
#include "esp_system.h"
static const char* TAG="App";
void App::run(){
    DeviceConfig cfg{}; ConfigStorage storage; DigitalIo io; CanBus can; WifiManager wifi; OtaManager ota; WatchdogManager wdt;
    esp_err_t nvs=nvs_flash_init();
    if(nvs==ESP_ERR_NVS_NO_FREE_PAGES||nvs==ESP_ERR_NVS_NEW_VERSION_FOUND){ nvs_flash_erase(); nvs_flash_init(); }
    storage.load(cfg);
    io.initSafe(); io.applyConfig(cfg);
    can.init(cfg.canBitrate); can.start();
    wdt.init();
    wifi.start(cfg);
    ota.start(cfg);
    io.releaseOutputs();
    can.send(CanProtocol::makeBoot(cfg.nodeId,1,0,0,static_cast<uint8_t>(esp_reset_reason()),1));
    ESP_LOGI(TAG,"Boot done");
}
