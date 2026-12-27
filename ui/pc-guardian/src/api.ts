import { invoke, isTauri } from '@tauri-apps/api/core'
import { z } from 'zod'

const problemSchema = z.object({
  sinceUtc: z.string(),
  error: z.string(),
})

const monitorStatusSchema = z.object({
  version: z.string(),
  startedAtUtc: z.string(),
  incidentCount: z.number(),
  problem: problemSchema.nullish(),
})

const apiStatusSchema = z.object({
  service: z.string(),
  version: z.string(),
  startedAtUtc: z.string(),
  monitor: monitorStatusSchema.nullable(),
})

const incidentSummarySchema = z.object({
  id: z.number(),
  timestampUtc: z.string(),
  authenticationMethod: z.string(),
  userName: z.string().nullable(),
  lockedSessionUser: z.string().nullish(),
  computerName: z.string(),
  attemptsInWindow: z.number(),
  captureSucceeded: z.boolean(),
  captureFailureReason: z.string().nullable(),
})

const incidentsSchema = z.array(incidentSummarySchema)

export type MonitorStatus = z.infer<typeof monitorStatusSchema>
export type ApiStatus = z.infer<typeof apiStatusSchema>
export type IncidentSummary = z.infer<typeof incidentSummarySchema>
export type Problem = z.infer<typeof problemSchema>

async function fetchJson(path: string): Promise<unknown> {
  const response = await fetch(path)

  if (!response.ok) throw new Error(`${path} returned ${response.status}`)

  return response.json()
}

async function invokeCommand(command: string, args?: Record<string, unknown>): Promise<unknown> {
  try {
    return await invoke(command, args)
  } catch (reason) {
    throw new Error(String(reason), { cause: reason })
  }
}

async function load<T>(
  schema: z.ZodType<T>,
  command: string,
  path: string,
  args?: Record<string, unknown>,
): Promise<T> {
  const raw = isTauri() ? await invokeCommand(command, args) : await fetchJson(path)

  const result = schema.safeParse(raw)
  if (!result.success) throw new Error('the API returned an unexpected response')

  return result.data
}

export const getStatus = () => load(apiStatusSchema, 'get_status', '/api/status')

export const getIncidents = (take = 50) =>
  load(incidentsSchema, 'get_incidents', `/api/incidents?take=${take}`, { take })
