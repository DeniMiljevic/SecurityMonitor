import { invoke, isTauri } from '@tauri-apps/api/core'

export type MonitorStatus = {
  version: string
  startedAtUtc: string
  incidentCount: number
}

export type ApiStatus = {
  service: string
  version: string
  startedAtUtc: string
  monitor: MonitorStatus | null
}

export type IncidentSummary = {
  id: number
  timestampUtc: string
  authenticationMethod: string
  userName: string | null
  computerName: string
  attemptsInWindow: number
  captureSucceeded: boolean
  captureFailureReason: string | null
}

async function getJson<T>(path: string): Promise<T> {
  const response = await fetch(path)

  if (!response.ok) throw new Error(`${path} returned ${response.status}`)

  return (await response.json()) as T
}

async function invokeCommand<T>(command: string, args?: Record<string, unknown>): Promise<T> {
  try {
    return await invoke<T>(command, args)
  } catch (reason) {
    throw new Error(String(reason), { cause: reason })
  }
}

export const getStatus = () => (isTauri() ? invokeCommand<ApiStatus>('get_status') : getJson<ApiStatus>('/api/status'))

export const getIncidents = (take = 50) =>
  isTauri()
    ? invokeCommand<IncidentSummary[]>('get_incidents', { take })
    : getJson<IncidentSummary[]>(`/api/incidents?take=${take}`)
