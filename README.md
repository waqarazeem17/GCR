# Group Chat Room (GCR)

A multi-user chat room built for **Parallel & Distributed Computing Lab (AIL-302)**.

The project contains a console **TCP server** that handles every client on its own
thread, a **Windows Forms client** that stays responsive with `async` / `await`,
and an automatic **tester** with 15 socket tests plus a three-client demo.

**Stack:** C# · .NET 8 · TCP sockets · `Thread` · `lock` · Windows Forms · File I/O

**Result:** clean build with **0 errors / 0 warnings**, and
**`RESULT: 15 passed, 0 failed`**.

> **New here?** Read **[HOW_TO_USE.md](HOW_TO_USE.md)** for the full step-by-step
> guide with every command: build, server, clients, chat, tests, demo,
> two-computer setup, troubleshooting and a teacher demonstration script.

---

## Features

- Server listens on TCP port **9999** and accepts many clients at the same time.
- One background **thread per client** — a silent client cannot block the others.
- Shared client list protected by **`lock (clientsLock)`**.
- Messages are broadcast to **every** connected client, including the sender.
- First-line name handshake with checks for empty, too long and duplicate names.
- **`/list`** command shows who is online (reply only to the asker).
- **`exit`** command, plus cleanup when a client disconnects abruptly.
- Every join, message and leave is appended to **`chat_log.txt`** with a timestamp.
- Windows Forms client with a dark theme, colour-coded chat lines, Enter-to-send,
  connection timeout and clear error messages.
- **15 automatic tests** over real TCP sockets.
- **Demo mode** that acts as Waqar, Yusra and Maira against a running server.
- Single-port, single-room, no external libraries or NuGet packages.

---

## Screenshots

Three clients receiving the same messages:

![Three clients chatting](screenshots/06_demo_clients_part1.png)

The complete automatic test run:

![Automatic tests](screenshots/12_tests_output.png)

Server console during the demo:

![Server console](screenshots/05_server_console_during_demo.png)

All 15 console screenshots and the exact captured text are in
[`screenshots/`](screenshots/) and [`screenshots/raw_text/`](screenshots/raw_text/).

---

## Requirements

- **Windows 10 / Windows 11** — the GUI client uses Windows Forms.
- **.NET SDK 8.0 or newer**:

  ```bat
  dotnet --version
  ```

  Verified with .NET SDK **8.0.428**.

The server and tester are plain console apps and also run on Linux/macOS. The
client can be compiled on other systems but needs Windows to open its window.

---

## Project structure

```text
GCR/
|-- PdcChatRoom.sln
|-- ChatServer/
|   |-- ChatServer.csproj
|   `-- Program.cs              multi-threaded TCP server
|-- ChatClient/
|   |-- ChatClient.csproj
|   |-- Program.cs
|   `-- MainForm.cs             Windows Forms client
|-- ChatTester/
|   |-- ChatTester.csproj
|   `-- Program.cs              15 tests + demo + servertest
|-- screenshots/                console images + raw captured text
|-- reports/
|   |-- pndc-lab-proj-report.pdf
|   `-- pndc-lab-proj-report.docx
|-- run_server.bat / .sh
|-- run_client.bat / .sh
|-- run_tests.bat / .sh
|-- README.md
|-- HOW_TO_USE.md               full step-by-step usage guide
`-- .gitignore
```

---

## Build

Open a terminal in the project folder and run:

```bat
dotnet build PdcChatRoom.sln
```

Expected result:

```text
Build succeeded.
    0 Warning(s)
    0 Error(s)
```

---

## How to use

### Step 1 — Start the server

Double-click **`run_server.bat`**, or run:

```bat
dotnet run --project ChatServer
```

The console must show:

```text
=== PDC Chat Server listening on port 9999 ===
```

Keep this window open. It prints every event and writes `chat_log.txt` in the
current folder.

### Step 2 — Start three clients

Double-click **`run_client.bat`** three times, or open three terminals and run:

```bat
dotnet run --project ChatClient
```

In each client window:

1. Type a name: **`Waqar`**, **`Yusra`** and **`Maira`**.
2. Leave the server IP as **`127.0.0.1`**.
3. Click **Connect**.

Every window should show the green join lines for all three users:

```text
Waqar joined.
Yusra joined.
Maira joined.
```

### Step 3 — Chat

Type a message in the bottom box and press **Enter** (or click **Send**).
Every client sees the same line, for example:

```text
Waqar >> hello everyone
Yusra >> hi Waqar
Maira >> hey guys, PDC lab is fun
```

### Step 4 — Use the commands

| Command | Result |
|---|---|
| `hello everyone` | Public message to everyone. |
| `/list` | `Online (3): Waqar, Yusra, Maira` — visible only to the asker. |
| `exit` | Leaves the room politely (case-insensitive). |
| Empty message + Send | Rejected locally: `Type a message first`. Nothing is broadcast. |
| Duplicate name | New client gets `ERROR: The name 'Waqar' is already online.` |

### Step 5 — Open the chat log

The server writes **`chat_log.txt`** next to where it was started (the project
root when using `run_server.bat`). Open it in Notepad or run:

```bat
type chat_log.txt
```

Example:

```text
[2026-12-04 18:35:01] Waqar joined.
[2026-12-04 18:35:05] Waqar >> hello everyone
[2026-12-04 18:35:21] Maira left.
```

---

## Run the automatic tests

```bat
run_tests.bat
```

or:

```bat
dotnet run --project ChatTester --no-build
```

The tester starts its **own** server on port **19999** and runs 15 tests. The last
line must be:

```text
RESULT: 15 passed, 0 failed
```

The 15 tests cover: join messages, join broadcast, message broadcast, `/list`,
normal leave, abrupt disconnect, duplicate name, empty name, bad first line, 60
messages without loss, 25 simultaneous clients, empty message, the timestamped
log, and the server-down path.

### Run only the server-down test (T15)

```bat
dotnet run --project ChatTester --no-build -- servertest
```

This prints the real connection error, for example:

```text
Exception: System.Net.Sockets.SocketException (SocketError=ConnectionRefused, ErrorCode=10061): No connection could be made because the target machine actively refused it.
```

---

## Run the three-client demo

The demo needs a server already running on `127.0.0.1:9999`. It does **not**
start a server itself.

1. If you have not built yet: `dotnet build PdcChatRoom.sln`.
2. Start the server with `run_server.bat` and leave it open.
3. In a second terminal run:

   ```bat
   dotnet run --project ChatTester --no-build -- demo
   ```

The demo connects as Waqar, Yusra and Maira using real sockets. Every printed
line is a line the server really sent, labelled by window:

```text
--- Step 1: Waqar, Yusra and Maira connect ---
[Waqar's window] Waqar joined.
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

If it prints “Demo could not run”, the server is not listening on port 9999.

---

## Suggested demonstration for the teacher (about 5 minutes)

1. **Build:** show `dotnet build PdcChatRoom.sln` ending with `0 Warning(s)` and
   `0 Error(s)`.
2. **Server:** start `run_server.bat`; point at the port 9999 banner.
3. **Three clients:** connect as `Waqar`, `Yusra`, `Maira`; show the joins in all
   three windows.
4. **Chat:** send one message from each client; show that all three windows see
   every line.
5. **`/list`:** run it from Waqar; only Waqar gets the online list.
6. **Duplicate name:** open a fourth client as `Waqar`; show the red `ERROR:`.
7. **Empty message:** press Send with an empty box; show `Type a message first`.
8. **Leaving:** type `exit` in Maira's window (`Maira left.`), then close Yusra's
   window directly (`Yusra left.`).
9. **Log:** open `chat_log.txt`; show the timestamped history.
10. **Tests:** run `run_tests.bat`; show `RESULT: 15 passed, 0 failed`.
11. **Optional demo:** with the server still running, run the demo command.
12. **Stop:** close the clients, then press `Ctrl+C` in the server console.

---

## How it works

### Message protocol

One UTF-8 **line** is one message, terminated by `\n`. The client and server use
`StreamReader.ReadLine` / `StreamWriter.WriteLine` with `AutoFlush = true`.

| Direction | Text | Meaning |
|---|---|---|
| Client → Server | `NAME:Waqar` | Always the first line |
| Client → Server | `hello everyone` | Normal chat message |
| Client → Server | `/list` | Ask who is online (reply only to the asker) |
| Client → Server | `exit` | Leave the chat |
| Server → all | `Waqar joined.` | A user joined |
| Server → all | `Waqar >> hello everyone` | Chat message, echoed to the sender too |
| Server → all | `Waqar left.` | A user left or disconnected |
| Server → one | `Online (3): Waqar, Yusra, Maira` | Reply to `/list` |
| Server → one | `ERROR: <reason>` | Bad name or bad first line |

### Server

`Main` creates a `TcpListener` and loops on `AcceptTcpClient()`. Every accepted
socket is handed to `new Thread(() => HandleClient(tcp))` with
`IsBackground = true`. `HandleClient` reads `NAME:...`, validates the name,
checks for duplicates, and adds the client inside one `lock (clientsLock)`.
`Broadcast` writes the line to the log, the server console and every client
stream inside the same lock. A `finally` block removes the client and announces
`<name> left.` once.

### Client

All controls are built in code. **Connect** validates the name and IP, uses
`ConnectAsync` with a five-second timeout, sends `NAME:<name>`, enables the chat
controls and starts `ReadLoopAsync`. The read loop awaits `ReadLineAsync` and
adds each received line to the owner-drawn chat list, which colours joins,
messages, `/list` replies and leaves differently. **Send** trims the text,
rejects empty messages, awaits `WriteLineAsync`, and lets the server echo the
message back.

### Threads and the lock

If the server used one thread for all clients, one silent client would block
everybody. One thread per client avoids that. All those threads share the
`clients` list, so every read or write of the list happens inside
`lock (clientsLock)`. The lock is also held while broadcasting, so two threads
never write to the same client stream at the same time.

---

## Using two computers

1. On the **server PC**, run `ipconfig` and note the IPv4 address.
2. Allow **TCP port 9999** through Windows Firewall.
3. On the **client PC**, type that IPv4 address instead of `127.0.0.1` and click
   **Connect**.
4. Both computers must be on the same network. `127.0.0.1` works only on the
   same machine.

---

## Stop everything

- In each client: type `exit`, click **Disconnect**, or close the window.
- In the server console: press `Ctrl+C` or close the window.
- Only one server can use port 9999 at a time.

---

## Troubleshooting

| Problem | Fix |
|---|---|
| `Port 9999 is already in use. Close the other server first.` | Another server is running. Close it and start one server. |
| `Cannot connect: server is not running or IP is wrong` | Start the server, check the IP, and allow port 9999 through the firewall. |
| `ERROR: The name 'Waqar' is already online.` | Choose a different name; names must be unique while online. |
| `'dotnet' is not recognized` | Install the .NET 8 SDK and reopen the terminal. |
| Client window does not open | The Windows Forms client runs on Windows only. |
| Tests fail because port 19999 is busy | Close old tester/server processes and run again. |

---

## Limitations

- Messages are plain UTF-8 text over TCP; there is no encryption.
- There is no login or password — only a display name.
- All messages are public; there are no private messages.
- One room only; no channels or groups.
- A client that joins later does not receive earlier messages.
- The log grows without rotation or size limits.
- The server holds the client lock while writing to every client, so a very slow
  client can delay a broadcast.
- The GUI client is Windows-only.

---

## Documentation

- **Usage guide:** [`HOW_TO_USE.md`](HOW_TO_USE.md)
- **Report:** [`reports/pndc-lab-proj-report.pdf`](reports/pndc-lab-proj-report.pdf)
  (Word version: [`reports/pndc-lab-proj-report.docx`](reports/pndc-lab-proj-report.docx))
- **Screenshots:** [`screenshots/`](screenshots/)

---

## Quick command reference

| Action | Command |
|---|---|
| Build everything | `dotnet build PdcChatRoom.sln` |
| Start server | `run_server.bat` |
| Start one client | `run_client.bat` |
| Run all 15 tests | `dotnet run --project ChatTester --no-build` |
| Run only T15 (server down) | `dotnet run --project ChatTester --no-build -- servertest` |
| Run three-client demo | `dotnet run --project ChatTester --no-build -- demo` |
| Show the log | `type chat_log.txt` |
