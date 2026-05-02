#pragma once
#include <cstdint>

class Debouncer
{
public:
    explicit Debouncer(uint32_t debounceMs = 30) : m_debounceMs(debounceMs) {}
    bool update(bool sample, uint32_t nowMs)
    {
        if (sample != m_lastSample) { m_lastSample = sample; m_changeAt = nowMs; }
        if ((nowMs - m_changeAt) >= m_debounceMs && m_stable != m_lastSample) { m_stable = m_lastSample; return true; }
        return false;
    }
    bool value() const { return m_stable; }
private:
    uint32_t m_debounceMs{30};
    uint32_t m_changeAt{0};
    bool m_lastSample{false};
    bool m_stable{false};
};
