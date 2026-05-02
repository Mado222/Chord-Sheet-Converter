idf_component_register(
    SRCS
        "main.cpp"
        "app/App.cpp"
        "can/CanBus.cpp"
        "io/DigitalIo.cpp"
        "config/DeviceConfig.cpp"
        "config/ConfigStorage.cpp"
        "wifi/WifiManager.cpp"
        "ota/OtaManager.cpp"
        "diagnostics/WatchdogManager.cpp"
        "diagnostics/ErrorLog.cpp"
    INCLUDE_DIRS "."
)
