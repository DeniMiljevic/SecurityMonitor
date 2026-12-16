import { invoke } from '@tauri-apps/api/core'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getIncidents, getStatus } from './api'

vi.mock('@tauri-apps/api/core', () => ({ isTauri: () => true, invoke: vi.fn() }))

const invokeMock = vi.mocked(invoke)

beforeEach(() => {
  invokeMock.mockReset()
  vi.stubGlobal('fetch', vi.fn())
})

describe('getStatus in the desktop app', () => {
  it('asks the Rust side instead of fetching', async () => {
    invokeMock.mockResolvedValue({
      service: 'SecurityMonitor.Api',
      version: '1.0.0.0',
      startedAtUtc: '2026-11-26T08:00:00+00:00',
      monitor: null,
    })

    const status = await getStatus()

    expect(status.service).toBe('SecurityMonitor.Api')
    expect(invokeMock).toHaveBeenCalledWith('get_status', undefined)
    expect(fetch).not.toHaveBeenCalled()
  })

  it('fails with the reason from the Rust side', async () => {
    invokeMock.mockRejectedValue('no answer')

    await expect(getStatus()).rejects.toThrow(new Error('no answer'))
  })
})

describe('getIncidents in the desktop app', () => {
  it('passes how many incidents to take', async () => {
    invokeMock.mockResolvedValue([])

    await getIncidents(2)

    expect(invokeMock).toHaveBeenCalledWith('get_incidents', { take: 2 })
  })
})
