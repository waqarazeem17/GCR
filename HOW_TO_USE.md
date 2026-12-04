# How to Use — PDC Group Chat Room

Complete step-by-step guide for building, running, demonstrating and testing the
project on Windows.

---

## 1. What you need

- Windows 10 or Windows 11.
- .NET SDK 8.0 or newer.
- The project folder (the folder that contains `PdcChatRoom.sln`).

Check the SDK:

```bat
dotnet --version
```

Expected example:

```text
8.0.428
```

If this command is not recognized, install the .NET 8 SDK from Microsoft and
open a new terminal.

---

## 2. Open a terminal in the project folder

**Option A — File Explorer**

1. Open the project folder.
2. Click the address bar.
3. Type `cmd` and press Enter.

**Option B — VS Code / terminal**

Open the folder in VS Code, then open **Terminal → New Terminal**.

**Option C — PowerShell**

Right-click the folder and choose **Open in Terminal**.

All commands below are typed in this folder.

---

## 3. Build the project

```bat
dotnet build PdcChatRoom.sln
```

Expected output:

```text
Build succeeded.
    0 Warning(s)
    0 Error(s)
```

If you see errors, read the first error message; it usually names the file and
line. Run the build again after fixing it.

---

## 4. Start the server

**Easy way — double-click:**

```text
run_server.bat
```

**Command way:**

```bat
dotnet run --project ChatServer
```

The server window must show:

```text
=== PDC Chat Server listening on port 9999 ===
```

Keep this window open. It prints every join, message, `/list` request and leave.
It also writes `chat_log.txt`.

Do not start two servers on port 9999. The second one prints:

```text
Port 9999 is already in use. Close the other server first.
```

---

## 5. Start three clients

**Easy way — double-click `run_client.bat` three times.**

**Command way — open three separate terminals and run this in each:**

```bat
dotnet run --project ChatClient
```

In each client window:

1. Type a name:
   - first window: `Waqar`
   - second window: `Yusra`
   - third window: `Maira`
2. Leave the server IP as `127.0.0.1`.
3. Click **Connect**.

Each window should show the green join lines:

```text
Waqar joined.
Yusra joined.
Maira joined.
```

The status line at the bottom should say:

```text
Connected as Waqar
```

If you see a red `Cannot connect...` message, the server is not running or the
IP is wrong.

---

## 6. Chat

1. Click the message box at the bottom.
2. Type a message.
3. Press **Enter** or click **Send**.

Example:

```text
Waqar >> hello everyone
Yusra >> hi Waqar
Maira >> hey guys, PDC lab is fun
```

All three windows show every message, including the sender's own message.

The client colours lines by type:

- green: joins
- white: normal chat messages
- yellow: `/list` replies and leaves
- red: errors

---

## 7. Commands

Type these in the message box and press Enter.

| Command | What happens |
|---|---|
| `hello everyone` | Sends a public message to all clients. |
| `/list` | Shows who is online, only to you. Example: `Online (3): Waqar, Yusra, Maira` |
| `exit` | Leaves the chat politely. Case-insensitive. |
| Empty message + Send | Client shows `Type a message first`; nothing is sent. |
| Duplicate name | The new client receives `ERROR: The name 'Waqar' is already online.` |

### Test the duplicate-name error

1. Start a fourth client.
2. Type `Waqar` again.
3. Click **Connect**.
4. It gets the red `ERROR:` line and is disconnected.

The original Waqar keeps working normally.

### Test the empty message

1. Leave the message box empty.
2. Click **Send** or press Enter.
3. The status shows `Type a message first`.
4. No new chat line appears in any window.

### Test leaving normally

1. In Maira's window type `exit` and press Enter.
2. Waqar and Yusra see:

   ```text
   Maira left.
   ```

### Test an abrupt disconnect

1. Close Yusra's window with the **X** button (do not type `exit`).
2. Waqar sees:

   ```text
   Yusra left.
   ```

The server stays alive in both cases.

---

## 8. Show the chat log

The server writes `chat_log.txt` in the folder where the server was started
(the project root when using `run_server.bat`).

Open it with Notepad, or run:

```bat
type chat_log.txt
```

Example:

```text
[2026-12-04 18:35:01] Waqar joined.
[2026-12-04 18:35:01] Yusra joined.
[2026-12-04 18:35:03] Maira joined.
[2026-12-04 18:35:05] Waqar >> hello everyone
[2026-12-04 18:35:08] Yusra >> hi Waqar
[2026-12-04 18:35:10] Maira >> hey guys, PDC lab is fun
[2026-12-04 18:35:21] Maira left.
[2026-12-04 18:35:22] Yusra left.
[2026-12-04 18:35:24] Waqar left.
```

Every line starts with a timestamp. The file is appended, not overwritten.

---

## 9. Run the automatic tests

**Easy way:**

```text
run_tests.bat
```

**Command way:**

```bat
dotnet run --project ChatTester --no-build
```

If you have not built yet, run `dotnet build` first.

The tester starts its **own** server on port **19999**, so it does not disturb
a server running on 9999.

Expected last line:

```text
RESULT: 15 passed, 0 failed
```

Every test line should start with `[PASS]`, for example:

```text
[PASS] T1  Waqar connects and receives 'Waqar joined.'
[PASS] T5  /list replies only to the asker with all three names
[PASS] T15 Connecting to a closed port fails quickly (server-down path works)
RESULT: 15 passed, 0 failed
```

### What the 15 tests cover

| Test | Checks |
|---|---|
| T1 | First client connects and receives its join line |
| T2 | More clients connect; everyone sees the join lines |
| T3 | A message is broadcast to all clients |
| T4 | A second client's message reaches everyone |
| T5 | `/list` replies only to the asker |
| T6 | Normal `exit` produces `<name> left.` once |
| T7 | Abrupt disconnect produces `<name> left.`; server stays alive |
| T8 | Duplicate name is rejected; the real user is not disturbed |
| T9 | Empty name is rejected |
| T10 | A first line that is not `NAME:...` is rejected |
| T11 | 60 rapid messages arrive exactly once, without corruption |
| T12 | 25 simultaneous clients survive; server still works |
| T13 | An empty message is not broadcast |
| T14 | The log file contains timestamped join/message/leave lines |
| T15 | Connecting to a closed port fails quickly |

---

## 10. Run only the server-down test (T15)

```bat
dotnet run --project ChatTester --no-build -- servertest
```

Expected example:

```text
--- T15: server-down check ---
Trying to connect to 127.0.0.1:19998 (no server is running there)...
Exception: System.Net.Sockets.SocketException (SocketError=ConnectionRefused, ErrorCode=10061): No connection could be made because the target machine actively refused it.
[PASS] T15 Connecting to a closed port fails quickly (server-down path works)

RESULT: 1 passed, 0 failed
```

This proves the client/server handles a missing server without hanging or
crashing.

---

## 11. Run the three-client demo

The demo needs a server already running on `127.0.0.1:9999`. It does **not**
start a server.

1. Build once:

   ```bat
   dotnet build PdcChatRoom.sln
   ```

2. Start the server and leave it open:

   ```bat
   run_server.bat
   ```

3. In a second terminal run:

   ```bat
   dotnet run --project ChatTester --no-build -- demo
   ```

The demo acts as Waqar, Yusra and Maira using real TCP sockets. Every printed
line really came from the server, labelled by window:

```text
--- Step 1: Waqar, Yusra and Maira connect ---
[Waqar's window] Waqar joined.
[Waqar's window] Yusra joined.
[Yusra's window] Yusra joined.
--- Step 2: Waqar, Yusra and Maira send messages ---
[Waqar's window] Waqar >> hello everyone
[Yusra's window] Waqar >> hello everyone
--- Step 3: Waqar sends /list ---
[Waqar's window] Online (3): Waqar, Yusra, Maira
--- Step 4: a 4th client tries the duplicate name Waqar ---
[4th client's window] ERROR: The name 'Waqar' is already online.
--- Step 5: Waqar sends an empty line ---
Empty message sent: nobody received anything
--- Step 6: Maira sends exit ---
[Waqar's window] Maira left.
--- Step 7: Yusra closes her connection abruptly ---
[Waqar's window] Yusra left.
Demo finished.
```

If it says `Demo could not run`, start the server on port 9999 first.

---

## 12. Suggested demonstration for the teacher (5 minutes)

1. **Build**

   ```bat
   dotnet build PdcChatRoom.sln
   ```

   Point at `0 Warning(s)` and `0 Error(s)`.

2. **Start the server**

   ```bat
   run_server.bat
   ```

   Point at `=== PDC Chat Server listening on port 9999 ===`.

3. **Start three clients**

   Run `run_client.bat` three times. Connect as `Waqar`, `Yusra`, `Maira`
   with IP `127.0.0.1`.

4. **Chat**

   Send one message from each client. Show that all three windows display every
   message.

5. **`/list`**

   Send `/list` from Waqar. Only Waqar sees:

   ```text
   Online (3): Waqar, Yusra, Maira
   ```

6. **Duplicate name**

   Start a fourth client as `Waqar`. Show the red `ERROR:` line.

7. **Empty message**

   Click Send with an empty box. Show `Type a message first`.

8. **Leaving**

   Type `exit` in Maira's window, then close Yusra's window with **X**. Show
   `Maira left.` and `Yusra left.` in Waqar's window.

9. **Log file**

   Open `chat_log.txt` and show the timestamps.

10. **Tests**

    ```bat
    run_tests.bat
    ```

    Show `RESULT: 15 passed, 0 failed`.

11. **Optional demo**

    With the server still running:

    ```bat
    dotnet run --project ChatTester --no-build -- demo
    ```

12. **Stop**

    Close the clients, then press `Ctrl+C` in the server window.

---

## 13. Use it between two computers

1. On the **server PC**, open a terminal and run:

   ```bat
   ipconfig
   ```

   Note the IPv4 address, for example `192.168.1.20`.

2. Allow port **9999** through Windows Firewall:
   - Windows Security → Firewall & network protection →
     Allow an app through firewall, or
   - allow the server when Windows asks.

3. On the **client PC**, start a client and type the server's IPv4 address
   instead of `127.0.0.1`.

4. Click **Connect**.

Both computers must be on the same network. `127.0.0.1` means “this computer”,
so it only works when the server and client are on the same PC.

---

## 14. Stop everything

- In each client: type `exit`, click **Disconnect**, or close the window.
- In the server console: press `Ctrl+C` or close the window.
- Close the test/demo terminal.
- If port 9999 is stuck, close the old server before starting a new one.

---

## 15. Troubleshooting

| Problem | Cause | Fix |
|---|---|---|
| `Port 9999 is already in use...` | A server is already running | Close the other server, then start one |
| `Cannot connect: server is not running or IP is wrong` | No server, wrong IP, or firewall | Start the server, check the IP, allow port 9999 |
| `ERROR: The name '...' is already online.` | Name already used | Choose another name |
| `Type a message first` | Empty message | Type something before Send |
| `'dotnet' is not recognized` | SDK not installed / terminal not restarted | Install .NET 8 SDK, open a new terminal |
| Client window does not open | Wrong OS | The GUI client needs Windows |
| Tests fail because port 19999 is busy | Old test server still running | Close old tester/server processes, run again |
| Build fails after moving the folder | Old paths in `obj/` | Delete `bin` and `obj`, then `dotnet build` |

---

## 16. Command cheat sheet

| Action | Command |
|---|---|
| Check SDK | `dotnet --version` |
| Build everything | `dotnet build PdcChatRoom.sln` |
| Start server | `run_server.bat` |
| Start server (manual) | `dotnet run --project ChatServer` |
| Start one client | `run_client.bat` |
| Start client (manual) | `dotnet run --project ChatClient` |
| Run all tests | `run_tests.bat` |
| Run all tests (manual) | `dotnet run --project ChatTester --no-build` |
| Run only T15 | `dotnet run --project ChatTester --no-build -- servertest` |
| Run three-client demo | `dotnet run --project ChatTester --no-build -- demo` |
| Show the log | `type chat_log.txt` |
| Clean build output | delete `bin` and `obj`, then rebuild |

---

## 17. What each project does

| Folder | Type | Purpose |
|---|---|---|
| `ChatServer` | Console app | Listens on TCP 9999, one thread per client, broadcasts messages, writes the log |
| `ChatClient` | Windows Forms app | GUI for connecting, sending, receiving and showing coloured chat lines |
| `ChatTester` | Console app | 15 automatic socket tests, a three-client demo, and the T15-only mode |

---

## 18. Screenshots and report

- Console screenshots: `screenshots/`
- Raw captured text used for the images: `screenshots/raw_text/`
- Finished report: `reports/pndc-lab-proj-report.pdf` and `.docx`
