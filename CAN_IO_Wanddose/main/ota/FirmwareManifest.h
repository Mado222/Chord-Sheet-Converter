#pragma once
#include <cstdint>
struct FirmwareManifest { char device[32]{}; char hw_revision[8]{}; char channel[16]{}; char version[16]{}; uint32_t build{0}; char url[160]{}; char sha256[65]{}; uint32_t size{0}; uint16_t min_config_version{1}; };
