#include "diagnostics/WatchdogManager.h"
#include "esp_task_wdt.h"
bool WatchdogManager::init(){ return esp_task_wdt_init(8,true)==ESP_OK; }
bool WatchdogManager::registerTask(){ return esp_task_wdt_add(nullptr)==ESP_OK; }
bool WatchdogManager::feed(){ return esp_task_wdt_reset()==ESP_OK; }
