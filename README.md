# hold-fire-core

Core of Hold Fire, a web-based app for training shoot/no-shoot decisions.

## Repository layout

- `backend/`: the .NET backend: the API and the sweep job (`src/`), their tests (`tests/`), the solution and SDK settings, the Dockerfile for the backend images, and the development seed data (`tools/seed/`). Run `dotnet` commands from here.
- `web/`: the trainee web app (React, built and served by its own nginx container, ADR 0003). Run `npm` commands from here.
- `site/`: the public landing page, deployed on its own to GitHub Pages.
- `docs/`: product requirements (`prd/`) and architecture decisions (`adr/`).
- `docker-compose.yaml`: the whole local stack, with no cloud account needed. Start it from the repository root with `docker compose up --build`.

## Grading locally

The local stack grades with a stub that gives every answer the same score, so it needs no account. These environment variables change what `docker compose up` and `docker compose run --rm --build sweep` (`up --build` does not rebuild the sweep) use:

- `HOLDFIRE_GRADER_PROVIDER=Anthropic` with `HOLDFIRE_GRADER_API_KEY` set to a Claude API key grades with the real model. Each grade is a paid API call, and the submitted reasoning is sent to Anthropic.
- `HOLDFIRE_STUB_STOP=Refused` makes every stub answer fail, to see a "not graded" attempt.
- `HOLDFIRE_STUB_DELAY=00:00:05` makes the stub wait before it answers, to see the page's wait state.

The grading prompt and the banned phrases are files in `backend/tools/seed/`, loaded by the seed step.

`dotnet test` skips the prompt injection tests, which call the real model. To run them, from `backend/`:

```sh
HOLDFIRE_RUN_LLM_TESTS=1 HOLDFIRE_GRADER_API_KEY=<key> dotnet test --project tests/HoldFire.LlmTests
```

## License

SPDX-License-Identifier: BUSL-1.1

hold-fire-core is source-available under the [Business Source License 1.1](LICENSE) (BUSL-1.1), (c) 2026 Keith Mendoza.

- **You may** copy, modify, redistribute, and make non-production use of the code. Testing and development are non-production use.
- **Production use requires a commercial license.** There is no Additional Use Grant, so any production use (for example, running Hold Fire to train people) needs a commercial license from the Licensor. Promotional and discounted licenses are available for trainers and agencies.
- **On 2030-11-26** (or four years after a given version is first published, whichever comes first), that version converts to the [Apache License 2.0](https://www.apache.org/licenses/LICENSE-2.0).

For commercial licensing inquiries, open a [GitHub issue](https://github.com/keithmendozasr/hold-fire-core/issues) for now.

Keith Mendoza is the Licensor for now. Copyright and the Licensor role will be assigned to Keith's LLC once it is formed, and this file and LICENSE will be updated then.

BUSL-1.1 is not an OSI-approved open source license. See the [MariaDB BSL page](https://mariadb.com/bsl11/) for background.
