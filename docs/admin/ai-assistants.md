# AI assistants

AI works with ChefBot in two ways, both under **Settings → AI assistants**:

- **ChefBot's AI models** (admins): ChefBot itself asks a model you choose to
  [read recipes from photos](../using/recipes.md#from-a-photo) and to
  [suggest what a recipe is missing](../using/recipes.md#make-a-recipe-more-complete).
- **Connect your assistant** (everyone): ChefBot is an [MCP](https://modelcontextprotocol.io) server, so AI
  assistants such as Claude can work with your kitchen. You can ask one to plan next week, swap Tuesday's dinner for
  something with chicken, mark tonight's meal cooked, or add milk to the shopping list.

To do without AI, switch off **AI tools** under [Settings → Features](settings.md#features). Everything on this page then goes from
ChefBot, a library sweep under way stops, no model is asked and no assistant can connect. Models and tokens are kept for
when you turn it back on.

## AI models ChefBot uses

This part is for admins. Nothing is sent to a model until someone in the household asks: by reading a photo, by
pressing **Ask for suggestions** on a recipe, or by starting the library sweep below.

**At a glance** lists each task and the model it uses, marked **Default** when it falls back to the default model,
or **Not set up** when there is no model yet. Under **Models**, each model is one row showing its service, model
name, whether it's the default, whether its API key is saved, and the tasks it does. Select a row to open it and
change its fields, **Test** it, or **Remove** it. A row marked **Not saved** has changes waiting for **Save models**.

### Set up a model

1. Open **Settings → AI assistants**.
2. Under **Start from**, pick one, and press **Add a model**. Each choice only fills in the fields:

   | Start from | Talks to | Fill in |
   |---|---|---|
   | **Claude (Anthropic)** | Anthropic's API | An **API key** from the Claude Console, under API keys. The model starts as `claude-opus-5-5` |
   | **OpenAI** | `https://api.openai.com/v1` | An **API key** and the **Model** |
   | **Ollama on your network** | `http://ollama.local:11434/v1` | The **Address** of your Ollama server, ending in `/v1`, and the **Model**. No key |
   | **Another OpenAI-compatible service** | Any address | The **Address**, ending in `/v1`, the **Model**, and a key if the service needs one |

   LM Studio, OpenRouter, vLLM and other services that answer OpenAI's chat completions API work as
   **OpenAI-compatible**. An address on your own network is fine here, unlike for recipe links.
3. Choose the **Default model** in the new model's row. Every task uses it unless you choose another.
4. Press **Save models**, then open the model's row and press **Test**. It asks a short question and says whether the model answered.

API keys are never shown again after saving. Leave the key field empty to keep the saved one.

> [!NOTE]
> Reading photos needs a model that can see images. Claude and OpenAI's current models can. With Ollama, pull a
> vision model such as `qwen2.5vl` or `llama3.2-vision`.

### Use a different model for a task

With two or more models, **Which model does each task** lists each task:

- **Reading recipe photos**
- **Completing recipes**

Pick a model for one, or leave it on **The default model**. For example, read photos with a local model and complete
recipes with Claude. Removing a model sends its tasks back to the default.

### Complete sparse recipes

Once a model is set up, **Complete sparse recipes**, under **Recipe tools**, counts the recipes missing details: no description, no times, no
tags, ingredient lines without amounts, or steps that are short or missing. **Ask for suggestions** queues them all.
ChefBot asks the model about one recipe at a time in the background, and suggestions appear on each recipe as they're
ready. Find them on the **Recipes** tab with the **Has suggestions** filter.

> [!WARNING]
> Each recipe is sent to the model, which costs money with a paid service. A recipe is asked about again only after
> it changes, even if its suggestions were set aside.

### Keys and backups

API keys are kept in ChefBot's database and in [backups](backups-and-restore.md), like to-do app tokens. Keep backups
somewhere private.

## Connect an assistant to ChefBot

### What an assistant can do

Search and import recipes, read the week's plan, plan a week, swap, move or mark meals cooked, and look at or change
the pantry and the shopping list. Admin settings (people, stores, plan styles, backups and so on) aren't offered.

### Connect one

Under **Connect your assistant** there are two steps: **1. ChefBot's address** shows the MCP address to copy, and
**2. Your tokens** lists your tokens and makes new ones.

1. Open **Settings → AI assistants**.
2. Under **2. Your tokens**, in **Name for a new token**, enter the assistant it's for.
3. Pick how long it lasts in **Lasts**, and tick **Read-only** if the assistant only needs to look things up.
4. Press **Make a token**, and copy the token. It's shown only once.
5. Give the assistant the **MCP address**, `https://<ChefBot's address>:8443/mcp`, and the token, sent as the header
   `Authorization: Bearer <token>`.

#### Claude Code

ChefBot shows the exact command after making a token. It looks like this:

```sh
claude mcp add --transport http chefbot https://chefbot.local:8443/mcp --header "Authorization: Bearer chefbot_..."
```

#### Other assistants

Any client that supports MCP over Streamable HTTP with a custom header takes the same address and header.

### Tokens

- A token acts as the person who made it. Each person makes and revokes their own.
- **Read-only** tokens can only use the tools that change nothing, such as `search_recipes` and `get_current_plan`.
  The assistant isn't offered the others, and is told the token is read-only if it tries one. Things an assistant
  reads, such as imported recipe pages, could try to steer it, so give a token write access only when it needs it.
- A token lasts 30 days, 90 days, a year or until you revoke it, as chosen when it was made. The list shows when each
  one expires and when an assistant last used it.
- It stops working when it expires, is revoked or its account is removed, and when its owner's password is reset
  with a reset link. Changing your own password keeps your tokens unless you tick **Also revoke my API tokens**.
- **Revoke** a token on the same page when you stop using an assistant.
- Tokens aren't kept in backups, so after a restore, make new ones.
- Tokens only work on `/mcp`, not on the rest of the API.

### The assistant has to reach ChefBot

- An assistant running on your computer (such as Claude Code) can reach ChefBot on your home network.
- An assistant running in the cloud can't, unless ChefBot is reachable from the internet. See
  [Behind a reverse proxy](reverse-proxy.md).
- With ChefBot's own certificate, the machine running the assistant has to trust it. See
  [Trust the certificate](https-and-certificates.md#trust-the-certificate-on-your-devices).

## If something goes wrong

For photos and suggestions, see [Recipe import problems](../troubleshooting/recipe-imports.md#a-photo-wont-read). For
connected assistants, see [Notifications and integrations](../troubleshooting/notifications-and-integrations.md#ai-assistants).
