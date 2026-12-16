import { describe, expect, it } from 'vitest'
import { getIncidents, getStatus } from './api'
import { stubApi } from './test/fakeApi'

describe('getStatus', () => {
  it('returns the status from the API', async () => {
    stubApi({
      '/api/status': {
        service: 'SecurityMonitor.Api',
        version: '1.0.0.0',
        startedAtUtc: '2026-11-26T08:00:00+00:00',
        monitor: null,
      },
    })

    const status = await getStatus()

    expect(status.service).toBe('SecurityMonitor.Api')
    expect(status.monitor).toBeNull()
  })

  it('fails with the HTTP status when the API rejects the request', async () => {
    stubApi({ '/api/status': 401 })

    await expect(getStatus()).rejects.toThrow('/api/status returned 401')
  })

  it('fails when the API returns an unexpected shape', async () => {
    stubApi({ '/api/status': { service: 'SecurityMonitor.Api' } })

    await expect(getStatus()).rejects.toThrow('the API returned an unexpected response')
  })
})

describe('getIncidents', () => {
  it('asks for fifty incidents by default', async () => {
    const fetchMock = stubApi({ '/api/incidents?take=50': [] })

    await getIncidents()

    expect(fetchMock).toHaveBeenCalledWith('/api/incidents?take=50')
  })
})
