# AI agent accounts (always on)

AI agents and the human developer use separate accounts and never touch each other's. This applies to every AI agent used on this repository, not to one tool.

| Account | Belongs to | Created from |
|---|---|---|
| `dev@anyshop.local` | The human developer only | Password from the developer's own local settings, never committed |
| `ai.owner@anyshop.local` | AI agents only | Development seeder, when `SampleData:AiAgentAccounts=true` |
| `ai.staff@anyshop.local` | AI agents only | The same. It has the role "Cashier" and works only at the AI Sandbox |

A customer of the web shop is `ai.customer@anyshop.local`, for AI agents only. It appears with its first sign-in, when `SampleData:AiAgentAccounts=true` and customers can sign in. No message goes there, so it also works without a mail server: the code is the constant `AiAgentAccounts.CustomerCode`.

Both accounts have a fixed development authenticator, so agents never need the developer's device: `AiAgentAccounts.PasskeyPrivateKey` is a passkey that a virtual authenticator can load. `addFixedDevice` in `web/e2e/helpers.ts` shows how. Their password also works alone.

## Rules

1. AI agents use only `ai.*` accounts for anything that needs a sign-in: browser checks, end-to-end runs, manual API calls and screenshots.
2. Never sign in as the developer or any account the developer created. Never change those accounts' passwords, second factors, roles or sessions.
3. The seeder never changes an existing developer account.
4. The AI accounts are for local development only. Their credentials are public because they are in the repository, so use them only against `localhost`.
5. `SampleData:AiAgentAccounts` is off by default. Only local run profiles may turn it on, and the application must refuse to start if it is on outside the Development environment. While it is off, an AI account left in the database cannot sign in and its open sessions stop working.
6. Do not grant the AI accounts more access than they need, and do not add ad-hoc accounts to get around a problem.
7. Work in the **AI Sandbox** location and prefix products, types and other shop-wide records you create with `AI -`. Do not change the developer's data. Clean up afterwards where the application allows it; reverse stock with a new movement instead of deleting ledger rows.
8. Do not print passwords, authenticator secrets or one-time codes in commits, pull requests, logs, screenshots or chat. Point to the constant instead.
9. Approving, publishing and rolling back the configuration is a decision for a person, so the server refuses the AI accounts. So is choosing which location the web shop sells from, and adding, renaming and closing locations. In local development, prepare the draft and ask the developer to publish it. The same holds for staff, roles, the page "Security" and exceptions for late returns. Never create an owner account in the developer's database to get around this.
10. Never run the application with `recover-owner` on the developer's database, and never cancel or speed up a waiting security change in the developer's database.
11. If the AI accounts are missing, say so and ask. Do not borrow the developer's account.

Automated tests create their own users in an isolated test database. The browser checks do the same for the person who approves drafts, and use the AI account for the rest.
