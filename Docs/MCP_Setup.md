# Connecting Claude Code (VS Code) to Unity

The project uses **MCP for Unity** by CoplayDev, version **10.3.0**. It lets Claude
work in the open Unity Editor: create objects and prefabs, edit the scene, read the
console and start builds.

- Source: https://github.com/CoplayDev/unity-mcp (tag `v10.3.0`)
- License: MIT

It has two parts, and both must be version 10.3.0:

| Part | What it is | How you get it |
|---|---|---|
| Unity package `com.coplaydev.unity-mcp` | The bridge inside the Unity Editor | Already in `Packages/manifest.json`. Unity installs it when you open the project. |
| Python server `mcpforunityserver` | The program Claude talks to | `uvx` downloads and runs it. You only add a config file (step 3). |

## 1. Install uv

`uvx` comes with `uv`, a Python tool runner. It downloads a suitable Python by itself,
so you don't need to install Python separately.

**macOS**
```bash
brew install uv
```

If you don't use Homebrew:
```bash
curl -LsSf https://astral.sh/uv/install.sh | sh
```

**Windows (PowerShell)**
```powershell
winget install --id=astral-sh.uv -e
```

Restart the terminal (and VS Code), then find where `uvx` was installed. You need this path in step 3:

- macOS: `which uvx` prints a path such as `/opt/homebrew/bin/uvx` or `~/.local/bin/uvx`.
- Windows: `where uvx` prints a path such as `C:\Users\<you>\.local\bin\uvx.exe`.

## 2. Install Claude Code in VS Code

1. In VS Code, open the Extensions view (`Ctrl+Shift+X` on Windows, `Cmd+Shift+X` on macOS).
2. Search for **Claude Code**. The publisher must be **Anthropic**. Install it.
3. Open the Claude Code panel and sign in with your Claude account. You need a Pro/Max plan or Console API access.
4. Open the project folder `EscapeRoom` in VS Code: **File → Open Folder**. Open the folder that contains `Assets/` and `Packages/`.

## 3. Create `.mcp.json` in the project root

`.mcp.json` is in `.gitignore`, because it holds a path to your own machine. So everyone creates their own.

Create the file `EscapeRoom/.mcp.json`, next to `Assets/`, with this content. Put your path from step 1 in `command`.

**macOS**
```json
{
  "mcpServers": {
    "UnityMCP": {
      "type": "stdio",
      "command": "/opt/homebrew/bin/uvx",
      "args": ["--from", "mcpforunityserver==10.3.0", "mcp-for-unity", "--transport", "stdio"],
      "env": {
        "DISABLE_TELEMETRY": "true"
      }
    }
  }
}
```

**Windows.** In JSON, backslashes are doubled.
```json
{
  "mcpServers": {
    "UnityMCP": {
      "type": "stdio",
      "command": "C:\\Users\\<you>\\.local\\bin\\uvx.exe",
      "args": ["--from", "mcpforunityserver==10.3.0", "mcp-for-unity", "--transport", "stdio"],
      "env": {
        "DISABLE_TELEMETRY": "true"
      }
    }
  }
}
```

About these settings:

- `mcpforunityserver==10.3.0` pins the server to the same version as the Unity package. Do not remove the version.
- `DISABLE_TELEMETRY` turns off usage statistics. The telemetry checkbox in the Unity window does not reach the Python server, so it is set here.

## 4. Start the bridge in Unity

1. Open the project in Unity 6000.6.7f1 and wait until it finishes importing.
2. Open **Window → MCP for Unity → Toggle MCP Window**, or press `Ctrl+Shift+M` / `Cmd+Shift+M`.
3. Set **Transport** to **Stdio**.
4. Click **Start Session**. The status should change from *Disconnected* to connected.

Do this again after every Unity restart.

> **Do not click** these buttons in the MCP for Unity window:
>
> - **Configure**
> - **Configure Selected**
> - **Configure All Detected Clients**
> - **Install Skills**
>
> The Configure buttons rewrite `.mcp.json` without the pinned version and without the telemetry setting. Install Skills downloads extra files into your home folder `~/.claude/skills`. You don't need any of these: `.mcp.json` from step 3 is all the setup.

## 5. Connect Claude Code

1. Restart VS Code, or reload the window: `Ctrl+Shift+P` / `Cmd+Shift+P` → **Developer: Reload Window**. Claude Code reads `.mcp.json` when it starts.
2. Open the Claude Code panel. The first time, it asks whether to enable the project MCP server **UnityMCP**. Allow it.
3. Type `/mcp` in the Claude Code chat. **UnityMCP** should be shown as *connected*.
4. Test it: ask Claude, *"Read the Unity console"* or *"Which scene is open in Unity?"*

The first launch can take a minute, because `uvx` downloads the server and Python. After that it starts at once.

## Troubleshooting

| Problem | What to do |
|---|---|
| `/mcp` shows *failed* | Check the `command` path in `.mcp.json` (run `which uvx` / `where uvx` again), then reload VS Code. |
| Connected, but Claude says Unity is not responding | In Unity, open the MCP window and click **Start Session** (Transport: Stdio). Unity must be open with this project. |
| Two Unity projects open at once | Close the other one, or ask Claude to choose the instance named `EscapeRoom`. |
| Package errors after `git pull` | Close Unity and reopen the project. Unity re-resolves `Packages/manifest.json`. |

## Upgrading

Upgrade both parts together, to the same version:

1. In `Packages/manifest.json`, change the tag in the `com.coplaydev.unity-mcp` line (`#v10.3.0`).
2. In `.mcp.json`, change `mcpforunityserver==10.3.0`.

Read the release notes on GitHub before upgrading.
