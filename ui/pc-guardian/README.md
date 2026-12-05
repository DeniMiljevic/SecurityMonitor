# PC Guardian dashboard

A browser dashboard for the Security Monitor local API: whether the monitoring service is running, how many incidents there are and the newest incidents in your local time.

How it works, what it needs and how it keeps the API token out of the browser is described in the main README: [Dashboard (PC Guardian)](../../README.md#dashboard-pc-guardian).

## Quick start

Both Windows services must be running and your Windows user must be in `Api.DashboardUsers`.

```powershell
npm ci
npm run dev
```

Then open http://localhost:5173.

| Script                                    | What it does                                           |
| ----------------------------------------- | ------------------------------------------------------ |
| `npm run dev`                             | Development server with the API proxy, reloads on save |
| `npm test`                                | Vitest tests with a fake API                           |
| `npm run lint`                            | ESLint                                                 |
| `npm run format` / `npm run format:check` | Prettier: format the code / check that it is formatted |
| `npm run build`                           | Type check and production build into `dist/`           |

## Where things are

```
vite.config.ts          Dev server: forwards /api/* to 127.0.0.1:5788 and adds the token
src/
  main.tsx              Entry point: React root and the TanStack Query client
  App.tsx               Page layout
  api.ts                API client and the response types
  components/           StatusPanel, IncidentTable; each with its tests next to it
  test/                 Test setup, a fake API and a render helper with a fresh query client
```

The response types in `api.ts` follow `SecurityMonitor.Contracts` (`MonitorStatus`, `IncidentSummary`). Change both together.
