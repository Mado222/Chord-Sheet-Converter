#include "can/CanBus.h"
#include "board/BoardPins.h"
#include "esp_log.h"
#include "driver/twai.h"
static const char* TAG="CanBus";
bool CanBus::init(uint32_t bitrate){ twai_general_config_t g=TWAI_GENERAL_CONFIG_DEFAULT(BoardPins::CAN_TX,BoardPins::CAN_RX,TWAI_MODE_NORMAL); twai_timing_config_t t=TWAI_TIMING_CONFIG_250KBITS(); if(bitrate==125000) t=TWAI_TIMING_CONFIG_125KBITS(); else if(bitrate==500000) t=TWAI_TIMING_CONFIG_500KBITS(); twai_filter_config_t f=TWAI_FILTER_CONFIG_ACCEPT_ALL(); if(twai_driver_install(&g,&t,&f)!=ESP_OK){ESP_LOGE(TAG,"install fail");return false;} return true;}
bool CanBus::start(){ return twai_start()==ESP_OK; }
void CanBus::stop(){ twai_stop(); twai_driver_uninstall(); }
bool CanBus::send(const CanFrame &f){ twai_message_t m{}; m.identifier=f.id; m.data_length_code=f.dlc; for(int i=0;i<f.dlc&&i<8;i++) m.data[i]=f.data[i]; auto e=twai_transmit(&m,pdMS_TO_TICKS(10)); if(e!=ESP_OK) ESP_LOGW(TAG,"tx failed %d",e); return e==ESP_OK;}
