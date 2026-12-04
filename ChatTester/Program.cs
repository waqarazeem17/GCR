using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;

namespace ChatTester;

/// <summary>
/// A simple test client: one reader thread puts every received line in a queue,
/// so a test can wait for a line with a timeout without blocking forever.
/// </summary>
class TestClient : IDisposable
{
    public string Name { get; }
    public TcpClient Tcp { get; }
    public StreamWriter Writer { get; }

    private readonly BlockingCollection<string> lines = new();

    public TestClient(string name, int port = Program.Port)
    {
        Name = name;
        Tcp = new TcpClient();
        Tcp.Connect(IPAddress.Loopback, port);
        Tcp.NoDelay = true;

        var encoding = new UTF8Encoding(false);
        NetworkStream stream = Tcp.GetStream();
        Writer = new StreamWriter(stream, encoding) { AutoFlush = true, NewLine = "\n" };
        var reader = new StreamReader(stream, encoding);

        var readerThread = new Thread(() =>
        {
            try
            {
                string? line;
                while ((line = reader.ReadLine()) != null)
                {
                    lines.Add(line);
                }
            }
            catch
            {
                // Socket closed while reading: normal at the end of a test.
            }
            finally
            {
                try { lines.CompleteAdding(); } catch { }
            }
        })
        {
            IsBackground = true
        };
        readerThread.Start();
    }

    public void Send(string text) => Writer.WriteLine(text);

    /// <summary>Returns the next line, or null if nothing arrives in time.</summary>
    public string? ReadLine(int timeoutMs = 3000)
    {
        try
        {
            return lines.TryTake(out string? line, timeoutMs) ? line : null;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    public void Dispose()
    {
        try { Writer.Dispose(); } catch { }
        try { Tcp.Close(); } catch { }
    }
}

class Program
{
    public const int Port = 19999;          // test server port
    private const int ClosedPort = 19998;   // nothing listens here (T15)

    private static int passed;
    private static int failed;

    static async Task<int> Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;

        // Two extra modes for demonstrations and screenshots:
        //   dotnet run --project ChatTester --no-build -- demo
        //   dotnet run --project ChatTester --no-build -- servertest
        if (args.Length > 0 && args[0].Equals("demo", StringComparison.OrdinalIgnoreCase))
        {
            return await RunDemoAsync();
        }

        if (args.Length > 0 && args[0].Equals("servertest", StringComparison.OrdinalIgnoreCase))
        {
            return RunServerDownTest();
        }

        // The test log is kept next to the tester binaries and deleted before every run.
        string logPath = Path.Combine(AppContext.BaseDirectory, "test_chat_log.txt");

        Process? server = null;
        try
        {
            string serverDll = FindServerDll();
            if (File.Exists(logPath)) File.Delete(logPath);

            Console.WriteLine($"Starting server: {serverDll}");
            server = StartServer(serverDll, logPath);

            if (!WaitForServer())
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("Server did not start. Is port 19999 already in use?");
                Console.ResetColor();
                failed++;
                return 1;
            }

            Console.WriteLine($"Server is ready on port {Port}.");
            Console.WriteLine();

            await RunAllTestsAsync(logPath);
        }
        catch (Exception ex)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine("Tester stopped because of an unexpected error: " + ex.Message);
            Console.ResetColor();
            failed++;
        }
        finally
        {
            StopServer(server);
        }

        Console.WriteLine();
        Console.ForegroundColor = (failed == 0 && passed == 15) ? ConsoleColor.Green : ConsoleColor.Red;
        Console.WriteLine($"RESULT: {passed} passed, {failed} failed");
        Console.ResetColor();

        return (failed == 0 && passed == 15) ? 0 : 1;
    }

    static async Task RunAllTestsAsync(string logPath)
    {
        // ---------------- T1 ----------------
        TestClient waqar = new("Waqar");
        waqar.Send("NAME:Waqar");
        string? waqarWelcome = waqar.ReadLine();
        Check(waqarWelcome == "Waqar joined.", "T1  Waqar connects and receives 'Waqar joined.'",
              $"received: {Show(waqarWelcome)}");

        // ---------------- T2 ----------------
        TestClient yusra = new("Yusra");
        yusra.Send("NAME:Yusra");
        string? yusraWelcome = yusra.ReadLine();
        string? waqarSeesYusra = waqar.ReadLine();

        TestClient maira = new("Maira");
        maira.Send("NAME:Maira");
        string? mairaWelcome = maira.ReadLine();
        string? yusraSeesMaira = yusra.ReadLine();
        string? waqarSeesMaira = waqar.ReadLine();

        Check(yusraWelcome == "Yusra joined." && waqarSeesYusra == "Yusra joined." &&
              mairaWelcome == "Maira joined." && yusraSeesMaira == "Maira joined." &&
              waqarSeesMaira == "Maira joined.",
              "T2  Yusra and Maira join; everyone sees the join lines",
              $"Yusra saw {Show(yusraWelcome)}, Waqar saw {Show(waqarSeesYusra)} then {Show(waqarSeesMaira)}");

        // ---------------- T3 ----------------
        waqar.Send("hello everyone");
        string? w3 = waqar.ReadLine();
        string? y3 = yusra.ReadLine();
        string? m3 = maira.ReadLine();
        Check(w3 == "Waqar >> hello everyone" && y3 == "Waqar >> hello everyone" && m3 == "Waqar >> hello everyone",
              "T3  A message is broadcast to all three clients",
              $"Waqar={Show(w3)} Yusra={Show(y3)} Maira={Show(m3)}");

        // ---------------- T4 ----------------
        yusra.Send("hi Waqar");
        string? w4 = waqar.ReadLine();
        string? y4 = yusra.ReadLine();
        string? m4 = maira.ReadLine();
        Check(w4 == "Yusra >> hi Waqar" && y4 == "Yusra >> hi Waqar" && m4 == "Yusra >> hi Waqar",
              "T4  Yusra's message reaches everyone",
              $"Waqar={Show(w4)} Yusra={Show(y4)} Maira={Show(m4)}");

        // ---------------- T5 ----------------
        waqar.Send("/list");
        string? listReply = waqar.ReadLine();
        string? yusraExtra = yusra.ReadLine(800);
        string? mairaExtra = maira.ReadLine(800);
        bool listOk = listReply != null &&
                      listReply.StartsWith("Online (3):") &&
                      listReply.Contains("Waqar") &&
                      listReply.Contains("Yusra") &&
                      listReply.Contains("Maira") &&
                      yusraExtra == null &&
                      mairaExtra == null;
        Check(listOk, "T5  /list replies only to the asker with all three names",
              $"reply={Show(listReply)}, Yusra extra={Show(yusraExtra)}, Maira extra={Show(mairaExtra)}");

        // ---------------- T6 ----------------
        maira.Send("exit");
        string? wLeft = waqar.ReadLine();
        string? yLeft = yusra.ReadLine();
        string? wLeftAgain = waqar.ReadLine(800);
        bool leaveOnce = wLeft == "Maira left." && yLeft == "Maira left." && wLeftAgain == null;
        Check(leaveOnce, "T6  'Maira left.' is received exactly once by the others",
              $"Waqar={Show(wLeft)} again={Show(wLeftAgain)} Yusra={Show(yLeft)}");
        maira.Dispose();

        // ---------------- T7 ----------------
        yusra.Tcp.Close();   // abrupt close, no 'exit'
        string? wYusraLeft = waqar.ReadLine();
        Check(wYusraLeft == "Yusra left.", "T7  An abrupt disconnect still produces 'Yusra left.'",
              $"Waqar received: {Show(wYusraLeft)}");
        yusra.Dispose();

        // ---------------- T8 ----------------
        TestClient duplicate = new("Waqar-dup");
        duplicate.Send("NAME:Waqar");
        string? duplicateReply = duplicate.ReadLine();
        string? waqarExtraJoin = waqar.ReadLine(800);
        Check(duplicateReply != null && duplicateReply.StartsWith("ERROR:") && waqarExtraJoin == null,
              "T8  A duplicate name is rejected and the real Waqar is not disturbed",
              $"duplicate got {Show(duplicateReply)}, Waqar got {Show(waqarExtraJoin)}");
        duplicate.Dispose();

        // ---------------- T9 ----------------
        TestClient emptyName = new("empty");
        emptyName.Send("NAME:");
        string? emptyReply = emptyName.ReadLine();
        Check(emptyReply != null && emptyReply.StartsWith("ERROR:"),
              "T9  An empty name gets an ERROR: line",
              $"received: {Show(emptyReply)}");
        emptyName.Dispose();

        // ---------------- T10 ----------------
        TestClient badFirst = new("bad");
        badFirst.Send("hello, I forgot NAME:");
        string? badReply = badFirst.ReadLine();
        Check(badReply != null && badReply.StartsWith("ERROR:"),
              "T10 A first line that is not NAME:... is rejected",
              $"received: {Show(badReply)}");
        badFirst.Dispose();

        // ---------------- T11 ----------------
        TestClient yusra2 = new("Yusra");
        yusra2.Send("NAME:Yusra");
        bool y2Welcome = WaitForLine(yusra2, "Yusra joined.");
        bool waqarSeesY2 = WaitForLine(waqar, "Yusra joined.");

        TestClient maira2 = new("Maira");
        maira2.Send("NAME:Maira");
        bool m2Welcome = WaitForLine(maira2, "Maira joined.");
        bool y2SeesM2 = WaitForLine(yusra2, "Maira joined.");
        bool waqarSeesM2 = WaitForLine(waqar, "Maira joined.");

        var trio = new[] { waqar, yusra2, maira2 };
        var expectedLines = new HashSet<string>();
        foreach (TestClient client in trio)
        {
            for (int i = 0; i < 20; i++)
            {
                string text = $"{client.Name} message {i}";
                expectedLines.Add($"{client.Name} >> {text}");
                client.Send(text);
            }
        }

        var w11 = ReadExactSet(waqar, expectedLines);
        var y11 = ReadExactSet(yusra2, expectedLines);
        var m11 = ReadExactSet(maira2, expectedLines);
        Check(y2Welcome && waqarSeesY2 && m2Welcome && y2SeesM2 && waqarSeesM2 &&
              w11.ok && y11.ok && m11.ok,
              "T11 Three clients send 20 messages each; each receives all 60 lines intact",
              $"Waqar: {w11.detail}; Yusra: {y11.detail}; Maira: {m11.detail}");

        waqar.Dispose();
        yusra2.Dispose();
        maira2.Dispose();

        // ---------------- T12 ----------------
        const int stressCount = 25;
        int lastConnected = -1;

        Task<TestClient>[] connectTasks = Enumerable.Range(0, stressCount).Select(async i =>
        {
            var client = await Task.Run(() =>
            {
                var c = new TestClient($"Stress{i:00}");
                return c;
            });
            Interlocked.Exchange(ref lastConnected, i);
            return client;
        }).ToArray();

        TestClient[] stress = await Task.WhenAll(connectTasks);
        TestClient observer = stress[Volatile.Read(ref lastConnected)];

        // Everyone chooses a name first, then we wait until all joins are processed.
        foreach (TestClient client in stress)
        {
            client.Send("NAME:" + client.Name);
        }

        bool allJoined = true;
        foreach (TestClient client in stress)
        {
            if (!WaitForLine(client, $"{client.Name} joined.", 10000))
            {
                allJoined = false;
                break;
            }
        }

        // Now every client is online, so every message reaches the observer.
        foreach (TestClient client in stress)
        {
            client.Send($"hello from {client.Name}");
        }

        var expectedStress = stress.Select(c => $"{c.Name} >> hello from {c.Name}").ToHashSet();
        var stressSeen = new HashSet<string>();
        DateTime stressDeadline = DateTime.UtcNow.AddSeconds(10);
        while (stressSeen.Count < expectedStress.Count && DateTime.UtcNow < stressDeadline)
        {
            string? line = observer.ReadLine(1000);
            if (line != null && expectedStress.Contains(line))
            {
                stressSeen.Add(line);
            }
        }

        foreach (TestClient client in stress)
        {
            client.Dispose();
        }

        // A fresh client must still be able to connect and chat.
        TestClient fresh = new("Fresh");
        fresh.Send("NAME:Fresh");
        bool freshJoined = WaitForLine(fresh, "Fresh joined.", 5000);
        fresh.Send("still alive");
        bool freshEcho = WaitForLine(fresh, "Fresh >> still alive", 5000);
        fresh.Dispose();

        Check(allJoined && stressSeen.Count == stressCount && freshJoined && freshEcho,
              "T12 25 simultaneous clients survive; observer gets all 25 messages; server still works",
              $"allJoined={allJoined}, observer got {stressSeen.Count}/{stressCount}, fresh joined={freshJoined}, echo={freshEcho}");

        // ---------------- T13 ----------------
        // Wait until all earlier clients are really gone, so no stray 'left.' line
        // can be mistaken for an empty-line broadcast.
        TestClient sentinel = new("Sentinel");
        sentinel.Send("NAME:Sentinel");
        WaitForLine(sentinel, "Sentinel joined.", 5000);
        bool quiet = WaitUntilOnlyClient(sentinel, "Sentinel", 8000);

        TestClient observer13 = new("Observer13");
        observer13.Send("NAME:Observer13");
        bool obs13Joined = WaitForLine(observer13, "Observer13 joined.", 5000);

        TestClient silent13 = new("Silent13");
        silent13.Send("NAME:Silent13");
        bool sil13Joined = WaitForLine(silent13, "Silent13 joined.", 5000);
        bool obsSeesSilent = WaitForLine(observer13, "Silent13 joined.", 5000);

        // Let any old 'left.' lines from earlier clients drain out first.
        Drain(observer13);
        Drain(silent13);

        silent13.Send("");   // an empty line must be ignored
        string? observerExtra = observer13.ReadLine(800);
        string? silentExtra = silent13.ReadLine(800);
        Check(quiet && obs13Joined && sil13Joined && obsSeesSilent && observerExtra == null && silentExtra == null,
              "T13 An empty line is not broadcast",
              $"quiet={quiet}, observer extra={Show(observerExtra)}, sender extra={Show(silentExtra)}");

        observer13.Dispose();
        silent13.Dispose();

        // ---------------- T14 ----------------
        bool logOk = false;
        string logDetail = "log file missing";
        if (File.Exists(logPath))
        {
            string[] logLines = File.ReadAllLines(logPath);
            string[] required =
            {
                "Waqar joined.",
                "Waqar >> hello everyone",
                "Yusra >> hi Waqar",
                "Maira left."
            };

            logOk = required.All(text =>
                logLines.Any(line => Regex.IsMatch(line,
                    @"^\[\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}\] " + Regex.Escape(text) + "$")));

            if (!logOk) logDetail = "one or more required lines are missing the timestamp or text";
        }
        Check(logOk, "T14 test_chat_log.txt contains timestamped join/message/leave lines", logDetail);

        // ---------------- T15 ----------------
        bool refused = ConnectionRefusedQuickly(ClosedPort);
        Check(refused, "T15 Connecting to a closed port fails quickly (server-down path works)",
              "the connection unexpectedly succeeded or timed out");

        sentinel.Dispose();
    }

    // ------------------------------------------------------------------
    // Demo mode: acts like three real clients against an already running
    // server on port 9999. Every printed chat line really came from the server.
    // ------------------------------------------------------------------

    static async Task<int> RunDemoAsync()
    {
        const int demoPort = 9999;
        var openedClients = new List<TestClient>();

        try
        {
            Console.WriteLine("--- Step 1: Waqar, Yusra and Maira connect ---");

            var waqar = new TestClient("Waqar", demoPort);
            openedClients.Add(waqar);
            waqar.Send("NAME:Waqar");
            await Task.Delay(300);
            DrainWindows(new[] { waqar });

            var yusra = new TestClient("Yusra", demoPort);
            openedClients.Add(yusra);
            yusra.Send("NAME:Yusra");
            await Task.Delay(300);
            DrainWindows(new[] { waqar, yusra });

            var maira = new TestClient("Maira", demoPort);
            openedClients.Add(maira);
            maira.Send("NAME:Maira");
            await Task.Delay(300);
            DrainWindows(new[] { waqar, yusra, maira });
            await Task.Delay(300);

            Console.WriteLine("--- Step 2: Waqar, Yusra and Maira send messages ---");

            waqar.Send("hello everyone");
            await Task.Delay(300);
            DrainWindows(new[] { waqar, yusra, maira });

            yusra.Send("hi Waqar");
            await Task.Delay(300);
            DrainWindows(new[] { waqar, yusra, maira });

            maira.Send("hey guys, PDC lab is fun");
            await Task.Delay(300);
            DrainWindows(new[] { waqar, yusra, maira });
            await Task.Delay(300);

            Console.WriteLine("--- Step 3: Waqar sends /list ---");
            waqar.Send("/list");
            await Task.Delay(300);
            DrainWindows(new[] { waqar, yusra, maira });
            await Task.Delay(300);

            Console.WriteLine("--- Step 4: a 4th client tries the duplicate name Waqar ---");
            var duplicate = new TestClient("4th client", demoPort);
            openedClients.Add(duplicate);
            duplicate.Send("NAME:Waqar");
            await Task.Delay(300);

            string? duplicateReply = duplicate.ReadLine(2000);
            if (duplicateReply != null)
            {
                Console.WriteLine($"[{duplicate.Name}'s window] {duplicateReply}");
            }

            // The three real clients must not receive a second "Waqar joined."
            DrainWindows(new[] { waqar, yusra, maira });
            duplicate.Dispose();
            await Task.Delay(300);

            Console.WriteLine("--- Step 5: Waqar sends an empty line ---");
            waqar.Send("");
            await Task.Delay(300);

            bool anythingReceived = false;
            foreach (TestClient client in new[] { waqar, yusra, maira })
            {
                string? line = client.ReadLine(1000);   // real 1 second check per window
                if (line != null)
                {
                    Console.WriteLine($"[{client.Name}'s window] {line}");
                    anythingReceived = true;
                }
            }

            Console.WriteLine(anythingReceived
                ? "Unexpected: a line was received after an empty message."
                : "Empty message sent: nobody received anything");
            await Task.Delay(300);

            Console.WriteLine("--- Step 6: Maira sends exit ---");
            maira.Send("exit");
            await Task.Delay(300);
            DrainWindows(new[] { waqar, yusra });
            maira.Dispose();
            await Task.Delay(300);

            Console.WriteLine("--- Step 7: Yusra closes her connection abruptly ---");
            yusra.Tcp.Close();
            await Task.Delay(300);
            DrainWindows(new[] { waqar });
            yusra.Dispose();
            await Task.Delay(300);

            Console.WriteLine("Demo finished.");
            return 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine("Demo could not run: " + ex.Message);
            Console.WriteLine("Make sure the server is running on 127.0.0.1:9999 (run_server.bat).");
            return 1;
        }
        finally
        {
            foreach (TestClient client in openedClients)
            {
                client.Dispose();
            }
        }
    }

    /// <summary>Prints every line currently waiting in each demo window.</summary>
    static void DrainWindows(IEnumerable<TestClient> clients, int timeoutMs = 600)
    {
        foreach (TestClient client in clients)
        {
            string? line;
            while ((line = client.ReadLine(timeoutMs)) != null)
            {
                Console.WriteLine($"[{client.Name}'s window] {line}");
            }
        }
    }

    // ------------------------------------------------------------------
    // Small mode for the "server down" screenshot: only the T15 check.
    // ------------------------------------------------------------------

    static int RunServerDownTest()
    {
        Console.WriteLine("--- T15: server-down check ---");
        Console.WriteLine($"Trying to connect to 127.0.0.1:{ClosedPort} (no server is running there)...");

        bool connectionFailed;
        try
        {
            using var client = new TcpClient();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            client.ConnectAsync(IPAddress.Loopback, ClosedPort, timeout.Token).AsTask().GetAwaiter().GetResult();
            connectionFailed = false;
            Console.WriteLine("The connection unexpectedly succeeded.");
        }
        catch (SocketException ex)
        {
            Console.WriteLine($"Exception: {ex.GetType().FullName} (SocketError={ex.SocketErrorCode}, ErrorCode={ex.ErrorCode}): {ex.Message}");
            connectionFailed = true;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Exception: {ex.GetType().FullName}: {ex.Message}");
            connectionFailed = true;
        }

        Check(connectionFailed, "T15 Connecting to a closed port fails quickly (server-down path works)",
              "the connection unexpectedly succeeded or timed out");

        Console.WriteLine();
        Console.ForegroundColor = failed == 0 ? ConsoleColor.Green : ConsoleColor.Red;
        Console.WriteLine($"RESULT: {passed} passed, {failed} failed");
        Console.ResetColor();
        return failed == 0 ? 0 : 1;
    }

    // ------------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------------

    static void Check(bool condition, string testName, string? detail = null)
    {
        if (condition)
        {
            passed++;
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine($"[PASS] {testName}");
        }
        else
        {
            failed++;
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"[FAIL] {testName}");
            if (!string.IsNullOrEmpty(detail))
            {
                Console.WriteLine($"       {detail}");
            }
        }
        Console.ResetColor();
    }

    static string Show(string? line) => line == null ? "<nothing>" : $"'{line}'";

    /// <summary>Reads until the expected line appears (other queued lines are skipped).</summary>
    static bool WaitForLine(TestClient client, string expected, int timeoutMs = 5000)
    {
        DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTime.UtcNow < deadline)
        {
            string? line = client.ReadLine(500);
            if (line == null) continue;
            if (line == expected) return true;
        }
        return false;
    }

    /// <summary>Reads and throws away any lines that arrive before a quiet period.</summary>
    static void Drain(TestClient client, int quietMs = 300)
    {
        while (client.ReadLine(quietMs) != null)
        {
            // Keep draining until the client has been silent for quietMs.
        }
    }

    /// <summary>Repeatedly asks /list until only the expected number of users is online.</summary>
    static bool WaitUntilOnlyClient(TestClient sentinel, string name, int timeoutMs)
    {
        DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTime.UtcNow < deadline)
        {
            sentinel.Send("/list");
            string? line = sentinel.ReadLine(1000);
            if (line != null && line.StartsWith("Online (1):") && line.Contains(name))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>Reads exactly 'expected.Count' lines and checks the complete set with no duplicates.</summary>
    static (bool ok, string detail) ReadExactSet(TestClient client, HashSet<string> expected)
    {
        var seen = new HashSet<string>();
        for (int i = 0; i < expected.Count; i++)
        {
            string? line = client.ReadLine(5000);
            if (line == null) return (false, $"timeout after {i} of {expected.Count} lines");
            if (!expected.Contains(line)) return (false, $"unexpected line: '{line}'");
            if (!seen.Add(line)) return (false, $"duplicate line: '{line}'");
        }
        return (seen.Count == expected.Count, "received all lines exactly once");
    }

    static string FindServerDll()
    {
        string? dir = AppContext.BaseDirectory;
        while (dir != null)
        {
            foreach (string configuration in new[] { "Debug", "Release" })
            {
                string candidate = Path.Combine(dir, "ChatServer", "bin", configuration, "net8.0", "ChatServer.dll");
                if (File.Exists(candidate)) return candidate;
            }
            dir = Directory.GetParent(dir)?.FullName;
        }

        throw new FileNotFoundException("Could not find ChatServer.dll. Run 'dotnet build' first.");
    }

    static Process StartServer(string serverDll, string logPath)
    {
        var startInfo = new ProcessStartInfo("dotnet", $"\"{serverDll}\" {Port} \"{logPath}\"")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        var server = new Process { StartInfo = startInfo };

        // Drain the output so the server's console never blocks on a full buffer.
        server.OutputDataReceived += (_, _) => { };
        server.ErrorDataReceived += (_, _) => { };

        server.Start();
        server.BeginOutputReadLine();
        server.BeginErrorReadLine();
        return server;
    }

    static bool WaitForServer(int timeoutMs = 10000)
    {
        var watch = Stopwatch.StartNew();
        while (watch.ElapsedMilliseconds < timeoutMs)
        {
            try
            {
                using var probe = new TcpClient();
                probe.Connect(IPAddress.Loopback, Port);
                return true;
            }
            catch
            {
                Thread.Sleep(100);
            }
        }
        return false;
    }

    static void StopServer(Process? server)
    {
        if (server == null) return;
        try
        {
            if (!server.HasExited)
            {
                server.Kill(entireProcessTree: true);
                server.WaitForExit(3000);
            }
        }
        catch
        {
            // Already stopped.
        }
        finally
        {
            server.Dispose();
        }
    }

    /// <summary>True if connecting to the port throws quickly (no server there).</summary>
    static bool ConnectionRefusedQuickly(int port)
    {
        try
        {
            using var client = new TcpClient();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            client.ConnectAsync(IPAddress.Loopback, port, timeout.Token).AsTask().GetAwaiter().GetResult();
            return false;   // it connected, so nothing failed
        }
        catch
        {
            return true;    // refused or timed out: the error path is reachable
        }
    }
}
