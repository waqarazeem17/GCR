using System.Net;
using System.Net.Sockets;
using System.Text;

namespace ChatServer;

// Lab 9: small record of one connected user (name + socket + writer).
class ClientInfo
{
    public string Name = "";
    public TcpClient Tcp = null!;
    public StreamWriter Writer = null!;
}

class Program
{
    // Lab 9: shared list of online clients, protected by a lock.
    static readonly List<ClientInfo> clients = new();
    static readonly object clientsLock = new();   // protects 'clients'
    static readonly object logLock = new();       // protects the log file
    static readonly object consoleLock = new();   // keeps coloured console lines tidy

    static string logPath = "chat_log.txt";

    static void Main(string[] args)
    {
        // Optional arguments: port and log file path (the tester uses these).
        int port = (args.Length > 0 && int.TryParse(args[0], out int p)) ? p : 9999;
        if (args.Length > 1) logPath = args[1];

        var listener = new TcpListener(IPAddress.Any, port);
        try
        {
            listener.Start();
        }
        catch (SocketException)
        {
            PrintLine($"Port {port} is already in use. Close the other server first.", ConsoleColor.Red);
            Environment.Exit(1);
        }

        PrintLine($"=== PDC Chat Server listening on port {port} ===", ConsoleColor.Cyan);

        // Lab 8: accept TCP clients in an endless loop.
        while (true)
        {
            TcpClient tcp;
            try
            {
                tcp = listener.AcceptTcpClient();   // waits here for the next client
            }
            catch (SocketException)
            {
                break;                              // listener stopped, leave the loop
            }

            tcp.NoDelay = true;

            // Lab 9: one new thread per client.
            var thread = new Thread(() => HandleClient(tcp));
            thread.IsBackground = true;
            thread.Start();
        }

        listener.Stop();
    }

    /// <summary>Handles one client from the first NAME: line until it disconnects.</summary>
    static void HandleClient(TcpClient tcp)
    {
        ClientInfo? me = null;

        try
        {
            var encoding = new UTF8Encoding(false);   // UTF-8 without BOM
            NetworkStream stream = tcp.GetStream();
            var reader = new StreamReader(stream, encoding);
            var writer = new StreamWriter(stream, encoding) { AutoFlush = true, NewLine = "\n" };

            // If nobody sends a name within 15 seconds, drop the connection.
            tcp.ReceiveTimeout = 15000;
            string? firstLine = reader.ReadLine();
            tcp.ReceiveTimeout = 0;                    // normal chat can wait forever

            if (firstLine == null)
            {
                return;                                // disconnected before saying anything
            }

            string first = firstLine.Trim();
            if (!first.StartsWith("NAME:", StringComparison.OrdinalIgnoreCase))
            {
                SendError(writer, "First line must be NAME:<your name>.");
                return;
            }

            string name = first.Substring("NAME:".Length).Trim();

            // Validate the name before adding the client to the shared list.
            if (name.Length == 0)
            {
                SendError(writer, "Name cannot be empty.");
                return;
            }
            if (name.Length > 20)
            {
                SendError(writer, "Name is too long (maximum 20 characters).");
                return;
            }

            // Lab 9: check for a duplicate and add the client inside the same lock,
            // otherwise two clients could grab the same name at the same time.
            string? error = null;
            lock (clientsLock)
            {
                bool nameTaken = clients.Any(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));
                if (nameTaken)
                {
                    error = $"The name '{name}' is already online.";
                }
                else
                {
                    me = new ClientInfo { Name = name, Tcp = tcp, Writer = writer };
                    clients.Add(me);
                }
            }

            if (error != null)
            {
                SendError(writer, error);
                return;
            }

            Broadcast($"{me!.Name} joined.");

            // Message loop: one text line = one message.
            string? line;
            while ((line = reader.ReadLine()) != null)
            {
                string text = line.Trim();

                if (text.Length == 0)
                {
                    continue;                          // ignore empty lines
                }

                if (text.Equals("exit", StringComparison.OrdinalIgnoreCase))
                {
                    break;                             // the client wants to leave
                }

                if (text.Equals("/list", StringComparison.OrdinalIgnoreCase))
                {
                    // Bonus: answer only the client who asked.
                    string reply;
                    // Lab 9: read the shared list inside the lock.
                    lock (clientsLock)
                    {
                        reply = $"Online ({clients.Count}): {string.Join(", ", clients.Select(c => c.Name))}";

                        // Writing inside the lock also stops two threads writing to
                        // the same client stream at the same time.
                        try
                        {
                            me.Writer.WriteLine(reply);
                        }
                        catch
                        {
                            try { me.Tcp.Close(); } catch { }
                        }
                    }

                    PrintLine($"[server] /list from {me.Name}", ConsoleColor.DarkGray);
                    continue;
                }

                // A normal chat message goes to everyone, including the sender.
                Broadcast($"{me.Name} >> {text}");
            }
        }
        catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException)
        {
            // A closed window or lost network is normal; do not print a stack trace.
            PrintLine($"[server] Connection lost: {me?.Name ?? "unknown"}", ConsoleColor.DarkYellow);
        }
        catch (Exception ex)
        {
            // Last safety net: one bad client must never stop the server.
            PrintLine($"[server] Unexpected client error: {ex.Message}", ConsoleColor.Red);
        }
        finally
        {
            // Announce the leave only once, and only if the client had joined.
            if (me != null)
            {
                bool removed;
                lock (clientsLock)
                {
                    removed = clients.Remove(me);
                }

                if (removed)
                {
                    Broadcast($"{me.Name} left.");
                }
            }

            try { tcp.Close(); } catch { }
        }
    }

    /// <summary>Sends a message to every online client, the console and the log file.</summary>
    static void Broadcast(string text)
    {
        // Lab 7: write every broadcast line to the log file.
        SaveToLog(text);

        ConsoleColor colour = ConsoleColor.Gray;
        if (text.EndsWith("joined.", StringComparison.Ordinal)) colour = ConsoleColor.Green;
        else if (text.EndsWith("left.", StringComparison.Ordinal)) colour = ConsoleColor.Yellow;
        PrintLine(text, colour);

        // Lab 9: lock stops two threads changing the list at the same time.
        lock (clientsLock)
        {
            // Work on a copy so a client can be removed safely.
            foreach (ClientInfo client in clients.ToList())
            {
                try
                {
                    client.Writer.WriteLine(text);
                }
                catch
                {
                    // One broken client must not stop the others from receiving.
                    try { client.Tcp.Close(); } catch { }
                }
            }
        }
    }

    /// <summary>Appends one timestamped line to the chat log.</summary>
    static void SaveToLog(string text)
    {
        // Lab 7: File.AppendAllText adds a new line without deleting old ones.
        lock (logLock)
        {
            try
            {
                File.AppendAllText(logPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {text}{Environment.NewLine}");
            }
            catch (Exception ex)
            {
                // A log problem must never crash the server.
                PrintLine($"[server] Log error: {ex.Message}", ConsoleColor.Red);
            }
        }
    }

    /// <summary>Sends an ERROR: line to one client and prints it on the server.</summary>
    static void SendError(StreamWriter writer, string reason)
    {
        try
        {
            writer.WriteLine("ERROR: " + reason);
        }
        catch
        {
            // The client may already be gone; nothing else to do.
        }

        PrintLine($"[server] Rejected client: {reason}", ConsoleColor.Red);
    }

    /// <summary>Prints one coloured line safely from any thread.</summary>
    static void PrintLine(string text, ConsoleColor colour = ConsoleColor.Gray)
    {
        lock (consoleLock)
        {
            Console.ForegroundColor = colour;
            Console.WriteLine(text);
            Console.ResetColor();
        }
    }
}
