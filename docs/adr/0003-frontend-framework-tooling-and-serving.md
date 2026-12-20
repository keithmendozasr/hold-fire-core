# ADR-0003: Frontend framework, tooling and serving

- **Status:** Accepted
- **Date:** 2026-12-20
- **Deciders:** Keith Mendoza (product owner and code owner)
- **Related PRDs:** PRD-0001, PRD-0004, PRD-0005

## Context

The backend of the scenario run ([PRD 0004](../prd/0004-scenario-run.md)) is built, and trainees need screens to use it. [ADR 0002](0002-backend-language-framework-and-hosting.md) chose the backend's tools and left "frontend tools" to the frontend decision. [PRD 0001](../prd/0001-product-vision.md#test-plan) defines a component layer and a frontend E2E layer and says tool choices belong in ADRs.

The forces on it:

- **Phone and desktop browsers.** The run must work well in a phone browser; there is no native app (0001 Non-goals, 0004 Goals).
- **Timing on the page.** The page shows the image only after Ready, reports when it rendered, hides it after the display time, and runs a 5-second call clock (0004 2.1, 3.2, 4.1). The server stays the authority on every timing rule (0004 4.3); the page only has to report and display faithfully. Component tests drive these timers with a fake clock (0004 T5, T8, T9).
- **One origin.** The session cookie is `SameSite=Strict`, and the page reports leaving with `navigator.sendBeacon` (0004 6.1), which sends cookies only to the page's own origin. The app and the API must be served from one origin.
- **Portable, and runs with `docker compose up`.** ADR 0002 requires every part of the service to run on Docker Desktop with no cloud account, as OCI images that run on AWS, Google Cloud and Azure.
- **Brand.** The existing design tokens and self-hosted fonts in `site/` are reused; no new colors and no font CDNs (CLAUDE.md Brand).
- **Licensing, and latest stable with hang-back** (CLAUDE.md License and Workflow rules).

## Decision

**Framework and language.** We will build the frontend as a single-page app in React 19.3, written in TypeScript (`.ts` and `.tsx`) with `strict` on, at the ECMAScript 2026 level. Vite strips the types without checking them and builds with `build.target: 'es2026'`, so syntax past ES2026 is not transpiled; `tsc` checks the types as its own step, in development and in CI. We use TypeScript 6.0, not 7: typescript-eslint, which ESLint needs to read TypeScript, supports only versions below 6.1, so moving to 7 waits for it. The app lives in its own top-level `web/` folder, apart from `site/`, which is deployed on its own.

**API contracts checked at the boundary with Zod.** The API client is the one module that talks to the API. Each response body the page reads has a Zod schema there, and the client's types are inferred from the schemas, so the type a screen sees and the check on the wire are one definition. A response that does not match fails in the client, with the Zod error naming the field as its cause, rather than as `undefined` deep in a screen. Zod is used only at this boundary: the text rules on what the trainee types stay plain functions, mirroring the server's (0004 4.2, 5.1).

**No router or state library.** The app is a few screens (sign-in, library, run). A reload or back during a run counts as leaving, which abandons the attempt (0004 6.1), so URLs per run step would add nothing. Screens are chosen with React state, and the run is a reducer. A router is added when a later PRD needs addressable pages (for example history in [PRD 0006](../prd/0006-history-and-grade-disputes.md)).

**Styling.** Plain CSS on a copy of the tokens and fonts from `site/`. No CSS framework: the screens are a centered column and a full-page image overlay, and a framework's palette would have to be cut back to the brand's colors and its accent use undone.

**Build and lint.** Vite builds the app and serves it in development. ESLint uses the flat config with `@eslint/js` and typescript-eslint recommended rules and `eslint-plugin-react-hooks`. npm is the package manager, with a committed `package-lock.json`, and Node is the current LTS line (26), pinned in `.nvmrc` and the build image.

**Serving: a separate web container.** We will ship the frontend as its own OCI image, built from `nginxinc/nginx-unprivileged` (non-root, like the API image). nginx serves the built files and reverse-proxies `/api/` to the API with the prefix stripped, so the browser sees one origin. The client prefixes `/api` to every API path, including the image link the API returns at Ready. nginx sends `Cache-Control: no-store` on `index.html`, long-lived caching on the hashed assets, and a `Content-Security-Policy` that allows only the app's own origin. The API's own response headers, including `no-store` on the image (0004 3.1), pass through untouched, and nginx keeps no proxy cache. In Docker Compose the web container is the browser's entry point; in development the Vite dev server proxies `/api` the same way. On each cloud, the two images run as two services on the same managed container host, with only the web container public.

**Frontend test tooling.**

- **Cypress** for both the component layer and the frontend E2E layer, so one tool, one API and one fake clock (`cy.clock()` and `cy.tick()`) serve both.
- **Component tests** mount one component with the API client injected through React context, and stub it with `cy.stub()`. They check what the page reports and shows, never what the server does with it (0004 T8, T9).
- **E2E tests** run against the whole Docker Compose stack (web, API, PostgreSQL, seed data), signing in through the dev-only sign-in, and stay on the main path (0004 T7).
- **Cypress Cloud** is not used; runs are local and in GitHub Actions only.

## Consequences

- Two images to deploy instead of one, and each host needs the two services wired as one public origin. In exchange, static files are served by nginx and caching rules for the app live in one config file, away from the API.
- The API needs no static-file or SPA-fallback code, and frontend builds do not touch the .NET build.
- The types are checked only by `tsc`, never by the Vite build or the dev server, so CI runs the type check as its own step, and a type error does not stop a local build.
- The API's response shapes exist in both the backend's records and the client's Zod schemas, with nothing generating one from the other. A mismatch is caught when a response is parsed, at run time in the E2E test or in use, not at build time.
- Zod adds to the bundle the page loads before a run.
- TypeScript stays below 6.1 until typescript-eslint supports TypeScript 7.
- The text limits (0004 4.2, 5.1) exist in both the backend and the client. The server is authoritative, and the two copies must change together.
- Cypress downloads a browser-automation binary on install. CI caches it, and developers need a desktop or WSL with a display server or headless mode to run it.
- E2E tests need the compose stack running, so they run in the compose CI job, not in the frontend build job.
- Adding a router or a state library later is a normal dependency change, reviewed for license, not a reversal of this ADR.

## Alternatives considered

- **Plain JavaScript.** No compile step and no type definitions to keep up, and the API surface is small. Not chosen: the run passes attempt, timing and report data between the API and several screens, where a renamed or missing field fails silently in plain JavaScript.
- **TypeScript with hand-written API types and no runtime check.** Smaller, but nothing checks the types against what the server sends, so a mismatch still fails silently.
- **TypeScript types generated from an OpenAPI document.** Catches mismatches at build time, but the API publishes no OpenAPI document yet. Adding one is a backend decision, for a later ADR.
- **The API serving the static build.** One image and no proxy, using ASP.NET Core's static files with a SPA fallback. Not chosen: the code owner wants the frontend served separately, so the API stays an API and the frontend can be rebuilt and cached on its own.
- **Caddy as the web server.** Simpler config, but its official image runs as root by default. The unprivileged nginx image matches ADR 0002's non-root images.
- **Playwright.** A strong E2E tool with its own component testing, which is still experimental. Cypress gives one mature tool for both layers, and 0001 names it as the example component tool.
- **Vitest with Testing Library** for component tests. Fast, but runs in a simulated DOM; Cypress component tests run in a real browser, which matters for image load events, layout and visibility events.
- **A router (React Router) and a state library.** Nothing in 0004 needs them; see Decision.
- **Bootstrap.** Its theme colors and validation styles would have to be stripped back to the brand's palette, and 6.0 is in alpha, so starting on 5.3 means a migration soon.

## Dependencies and licensing

| Dependency | Used for | License |
| --- | --- | --- |
| React, React DOM | UI framework | MIT |
| Vite, @vitejs/plugin-react | Build and dev server | MIT |
| TypeScript | Type checking | Apache-2.0 |
| @types/react, @types/react-dom, @types/node | Type definitions | MIT |
| Zod | API response checks | MIT |
| ESLint, @eslint/js, typescript-eslint, eslint-plugin-react-hooks | Linting | MIT |
| Cypress | Component and E2E tests | MIT |
| Node.js | Build tooling | MIT |
| nginx (`nginxinc/nginx-unprivileged` image) | Serving and reverse proxy | BSD-2-Clause; base OS packages under their own open-source licenses |
| IBM Plex Sans, IBM Plex Mono, Barlow Condensed (copied from `site/fonts`) | Brand fonts | SIL Open Font License 1.1 |

None is copyleft. Exact versions are pinned in `web/package.json` and the Dockerfile when the project is created, at the latest stable release, following the hang-back rule in CLAUDE.md.
