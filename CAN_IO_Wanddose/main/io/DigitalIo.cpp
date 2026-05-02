#include "io/DigitalIo.h"
#include "board/BoardPins.h"
#include "esp_log.h"

static const char *TAG="DigitalIo";
static constexpr gpio_num_t PS_PINS[8]={BoardPins::PS1,BoardPins::PS2,BoardPins::PS3,BoardPins::PS4,BoardPins::PS5,BoardPins::PS6,BoardPins::PS7,BoardPins::PS8};
static constexpr gpio_num_t PA_PINS[3]={BoardPins::PA5,BoardPins::PA6,BoardPins::PA7};

bool DigitalIo::initSafe(){
    for (auto p: PS_PINS){ gpio_reset_pin(p); gpio_set_direction(p, GPIO_MODE_OUTPUT); gpio_set_level(p,0);} 
    for (auto p: PA_PINS){ gpio_reset_pin(p); gpio_set_direction(p, GPIO_MODE_INPUT);} 
    m_outputsEnabled=false; m_psBitmap=0; return true;
}
bool DigitalIo::applyConfig(const DeviceConfig &cfg){ m_cfg=cfg; for(int i=0;i<3;i++){ gpio_pull_mode_t pm=GPIO_FLOATING; if(cfg.paPullMode[i]==1) pm=GPIO_PULLUP_ONLY; else if(cfg.paPullMode[i]==2) pm=GPIO_PULLDOWN_ONLY; gpio_set_pull_mode(PA_PINS[i],pm);} return true; }
void DigitalIo::releaseOutputs(){ m_outputsEnabled=true; setPsOutputBitmap(0xFF,m_cfg.psOutputInitialStateBitmap);} 
uint8_t DigitalIo::readPaInputBitmap(){ uint8_t bm=0; for(int i=0;i<3;i++){ bool v=gpio_get_level(PA_PINS[i]); if(m_cfg.paInvert[i]) v=!v; if(v) bm|=(1<<i);} return bm; }
void DigitalIo::setPsOutputBitmap(uint8_t mask,uint8_t values){ if(!m_outputsEnabled) values=m_cfg.psOutputSafeStateBitmap; for(int i=0;i<8;i++){ if(mask&(1<<i)){ bool v=(values&(1<<i)); if(m_cfg.psInvert[i]) v=!v; gpio_set_level(PS_PINS[i],v?1:0); if(values&(1<<i)) m_psBitmap|=(1<<i); else m_psBitmap&=~(1<<i);} } }
uint16_t DigitalIo::getChannelState() const { return static_cast<uint16_t>(m_psBitmap)<<8 | m_lastPaBitmap; }
uint8_t DigitalIo::pollInputChanges(uint32_t nowMs){ uint8_t current=0,changed=0; for(int i=0;i<3;i++){ bool s=gpio_get_level(PA_PINS[i]); if(m_cfg.paInvert[i]) s=!s; if(m_debouncers[i].update(s,nowMs)) changed|=(1<<i); if(m_debouncers[i].value()) current|=(1<<i);} m_lastPaBitmap=current; return changed; }
