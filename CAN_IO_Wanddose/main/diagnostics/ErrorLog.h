#pragma once
#include <cstdint>
struct ErrorLog { uint32_t canTxErrors{0}; uint32_t canRxOverflow{0}; uint32_t otaErrors{0}; };
