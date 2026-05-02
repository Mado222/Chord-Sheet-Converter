#pragma once

#include "driver/gpio.h"

namespace BoardPins
{
    constexpr gpio_num_t CAN_RX = GPIO_NUM_6;
    constexpr gpio_num_t CAN_TX = GPIO_NUM_7;
    constexpr gpio_num_t PS1 = GPIO_NUM_8;
    constexpr gpio_num_t PS2 = GPIO_NUM_9;
    constexpr gpio_num_t PS3 = GPIO_NUM_10;
    constexpr gpio_num_t PS4 = GPIO_NUM_11;
    constexpr gpio_num_t PS5 = GPIO_NUM_4;
    constexpr gpio_num_t PS6 = GPIO_NUM_3;
    constexpr gpio_num_t PS7 = GPIO_NUM_2;
    constexpr gpio_num_t PS8 = GPIO_NUM_5;
    constexpr gpio_num_t PA5 = GPIO_NUM_1;
    constexpr gpio_num_t PA6 = GPIO_NUM_13;
    constexpr gpio_num_t PA7 = GPIO_NUM_12;
}
