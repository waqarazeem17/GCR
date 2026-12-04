using System.Drawing;
using System.Net.Sockets;
using System.Text;
using System.Windows.Forms;

namespace ChatClient;

/// <summary>
/// The chat window. Every control is created in code (no Designer file),
/// and the network work uses async / await so the window never freezes (Lab 10).
/// </summary>
public class MainForm : Form
{
    // ----- Required controls (exact names) -----
    private readonly TextBox txtName = new();
    private readonly TextBox txtServerIP = new();
    private readonly Button btnConnect = new();
    private readonly TextBox txtMessage = new();
    private readonly Button btnSend = new();
    private readonly ListBox lstChat = new();
    private readonly Label lblStatus = new();

    // ----- Dark theme colours -----
    private static readonly Color BackgroundColor = Color.FromArgb(30, 31, 43);    // #1E1F2B
    private static readonly Color PanelColor = Color.FromArgb(38, 40, 55);         // #262837
    private static readonly Color TextColor = Color.FromArgb(230, 232, 240);       // #E6E8F0
    private static readonly Color AccentColor = Color.FromArgb(108, 123, 255);     // #6C7BFF
    private static readonly Color AccentHoverColor = Color.FromArgb(139, 150, 255);
    private static readonly Color SuccessColor = Color.FromArgb(74, 222, 128);     // #4ADE80
    private static readonly Color WarningColor = Color.FromArgb(251, 191, 36);     // #FBBF24
    private static readonly Color ErrorColor = Color.FromArgb(248, 113, 113);      // #F87171
    private static readonly Color MutedColor = Color.FromArgb(138, 143, 163);      // #8A8FA3
    private static readonly Color InputColor = Color.FromArgb(46, 48, 69);         // #2E3045

    private readonly Font italicFont = new("Segoe UI", 10f, FontStyle.Italic);

    // ----- Networking state -----
    private TcpClient? client;
    private StreamReader? reader;
    private StreamWriter? writer;
    private bool connected;
    private string myName = "";
    private int connectionId;

    public MainForm()
    {
        BuildUi();
    }

    // ------------------------------------------------------------------
    // Building the UI (all in code)
    // ------------------------------------------------------------------

    private void BuildUi()
    {
        SuspendLayout();

        Text = "PDC Group Chat";
        ClientSize = new Size(760, 560);
        MinimumSize = new Size(640, 480);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = BackgroundColor;
        ForeColor = TextColor;
        Font = new Font("Segoe UI", 10f);
        AutoScaleMode = AutoScaleMode.Dpi;
        DoubleBuffered = true;

        // Root layout: header, chat area, message bar, status strip.
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = BackgroundColor,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 112f));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 62f));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 32f));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

        root.Controls.Add(BuildTopPanel(), 0, 0);
        root.Controls.Add(BuildChatPanel(), 0, 1);
        root.Controls.Add(BuildMessagePanel(), 0, 2);
        root.Controls.Add(BuildStatusLabel(), 0, 3);
        Controls.Add(root);

        btnConnect.Click += btnConnect_Click;
        btnSend.Click += async (_, _) => await SendCurrentMessageAsync();
        txtMessage.KeyDown += txtMessage_KeyDown;
        FormClosing += MainForm_FormClosing;

        AddChatLine("Welcome to PDC Group Chat. Type your name and press Connect.");

        ResumeLayout();
    }

    private Panel BuildTopPanel()
    {
        var panel = new Panel
        {
            Dock = DockStyle.Fill,
            Size = new Size(760, 112),   // matches the form width so anchors are correct
            BackColor = PanelColor,
            Margin = Padding.Empty
        };

        var title = new Label
        {
            Text = "PDC Group Chat",
            AutoSize = true,
            Font = new Font("Segoe UI", 15f, FontStyle.Bold),
            ForeColor = AccentColor,
            BackColor = Color.Transparent,
            Location = new Point(20, 8)
        };

        Label nameCaption = MakeCaption("Your name", 20, 47);
        Label serverCaption = MakeCaption("Server IP", 216, 47);

        txtName.BackColor = InputColor;
        txtName.ForeColor = TextColor;
        txtName.BorderStyle = BorderStyle.FixedSingle;
        txtName.Font = new Font("Segoe UI", 10f);
        txtName.Location = new Point(20, 67);
        txtName.Width = 180;
        txtName.MaxLength = 20;
        txtName.PlaceholderText = "Your name (e.g. Waqar)";
        txtName.TabIndex = 0;

        txtServerIP.BackColor = InputColor;
        txtServerIP.ForeColor = TextColor;
        txtServerIP.BorderStyle = BorderStyle.FixedSingle;
        txtServerIP.Font = new Font("Segoe UI", 10f);
        txtServerIP.Location = new Point(216, 67);
        txtServerIP.Width = 150;
        txtServerIP.Text = "127.0.0.1";
        txtServerIP.TabIndex = 1;

        ConfigureButton(btnConnect, "Connect");
        btnConnect.Location = new Point(610, 64);
        btnConnect.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        btnConnect.TabIndex = 2;

        panel.Controls.Add(title);
        panel.Controls.Add(nameCaption);
        panel.Controls.Add(serverCaption);
        panel.Controls.Add(txtName);
        panel.Controls.Add(txtServerIP);
        panel.Controls.Add(btnConnect);
        return panel;
    }

    private Panel BuildChatPanel()
    {
        var panel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = BackgroundColor,
            Padding = new Padding(16, 8, 16, 8),
            Margin = Padding.Empty
        };

        lstChat.Dock = DockStyle.Fill;
        lstChat.BackColor = PanelColor;
        lstChat.ForeColor = TextColor;
        lstChat.BorderStyle = BorderStyle.None;
        lstChat.DrawMode = DrawMode.OwnerDrawFixed;
        lstChat.ItemHeight = 26;
        lstChat.IntegralHeight = false;
        lstChat.SelectionMode = SelectionMode.None;
        lstChat.TabStop = false;
        lstChat.Font = new Font("Segoe UI", 10f);
        lstChat.DrawItem += lstChat_DrawItem;

        panel.Controls.Add(lstChat);
        return panel;
    }

    private Panel BuildMessagePanel()
    {
        var panel = new Panel
        {
            Dock = DockStyle.Fill,
            Size = new Size(760, 62),   // matches the form width so anchors are correct
            BackColor = PanelColor,
            Margin = Padding.Empty
        };

        txtMessage.BackColor = InputColor;
        txtMessage.ForeColor = TextColor;
        txtMessage.BorderStyle = BorderStyle.FixedSingle;
        txtMessage.Font = new Font("Segoe UI", 11f);
        txtMessage.Location = new Point(16, 14);
        txtMessage.Width = 584;
        txtMessage.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        txtMessage.PlaceholderText = "Type a message and press Enter...";
        txtMessage.Enabled = false;
        txtMessage.TabIndex = 3;

        ConfigureButton(btnSend, "Send");
        btnSend.Location = new Point(612, 13);
        btnSend.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        btnSend.Enabled = false;
        btnSend.TabIndex = 4;

        panel.Controls.Add(txtMessage);
        panel.Controls.Add(btnSend);
        return panel;
    }

    private Label BuildStatusLabel()
    {
        lblStatus.Dock = DockStyle.Fill;
        lblStatus.Text = "Not connected";
        lblStatus.ForeColor = MutedColor;
        lblStatus.BackColor = BackgroundColor;
        lblStatus.TextAlign = ContentAlignment.MiddleLeft;
        lblStatus.Padding = new Padding(20, 0, 20, 0);
        lblStatus.Font = new Font("Segoe UI", 9f);
        return lblStatus;
    }

    private static Label MakeCaption(string text, int x, int y)
    {
        return new Label
        {
            Text = text,
            AutoSize = true,
            ForeColor = MutedColor,
            BackColor = Color.Transparent,
            Location = new Point(x, y),
            Font = new Font("Segoe UI", 9f)
        };
    }

    private static void ConfigureButton(Button button, string text)
    {
        button.Text = text;
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = AccentHoverColor;
        button.FlatAppearance.MouseDownBackColor = AccentColor;
        button.BackColor = AccentColor;
        button.ForeColor = Color.White;
        button.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
        button.Cursor = Cursors.Hand;
        button.Width = 130;
        button.Height = 32;
        button.UseVisualStyleBackColor = false;

        // Slightly lighter colour while the mouse is over the button.
        button.MouseEnter += (_, _) => button.BackColor = AccentHoverColor;
        button.MouseLeave += (_, _) => button.BackColor = AccentColor;
    }

    // ------------------------------------------------------------------
    // Connect / disconnect
    // ------------------------------------------------------------------

    private async void btnConnect_Click(object? sender, EventArgs e)
    {
        if (connected)
        {
            await DisconnectAsync();
            return;
        }

        string name = txtName.Text.Trim();
        string ip = txtServerIP.Text.Trim();

        if (name.Length == 0)
        {
            SetStatus("Please type your name", WarningColor);
            txtName.Focus();
            return;
        }
        if (name.Length > 20)
        {
            SetStatus("Name must be 20 characters or fewer", WarningColor);
            txtName.Focus();
            return;
        }
        if (ip.Length == 0)
        {
            SetStatus("Please type the server IP", WarningColor);
            txtServerIP.Focus();
            return;
        }

        btnConnect.Enabled = false;
        SetStatus("Connecting...", MutedColor);

        var newClient = new TcpClient();
        try
        {
            // Lab 10: async connect with a 5 second timeout; the UI stays responsive.
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await newClient.ConnectAsync(ip, 9999, timeout.Token);

            var encoding = new UTF8Encoding(false);
            NetworkStream stream = newClient.GetStream();
            var newReader = new StreamReader(stream, encoding);
            var newWriter = new StreamWriter(stream, encoding) { AutoFlush = true, NewLine = "\n" };

            // The first line always tells the server our name.
            await newWriter.WriteLineAsync("NAME:" + name);

            client = newClient;
            reader = newReader;
            writer = newWriter;
            myName = name;
            connected = true;

            txtName.Enabled = false;
            txtServerIP.Enabled = false;
            txtMessage.Enabled = true;
            btnSend.Enabled = true;
            btnConnect.Text = "Disconnect";
            SetStatus($"Connected as {name}", SuccessColor);
            txtMessage.Focus();

            // Start receiving without blocking the window.
            int id = ++connectionId;
            _ = ReadLoopAsync(id, newReader);
        }
        catch (Exception)
        {
            try { newClient.Close(); } catch { }
            client = null;
            reader = null;
            writer = null;
            connected = false;
            SetStatus("Cannot connect: server is not running or IP is wrong", ErrorColor);
        }
        finally
        {
            // The button stays usable: "Disconnect" when connected, "Connect" otherwise.
            btnConnect.Enabled = true;
        }
    }

    private async Task DisconnectAsync()
    {
        if (connected && writer != null)
        {
            try { await writer.WriteLineAsync("exit"); } catch { }
        }

        SetDisconnectedState("Disconnected");
    }

    // ------------------------------------------------------------------
    // Receiving (async / await, Lab 10)
    // ------------------------------------------------------------------

    private async Task ReadLoopAsync(int id, StreamReader currentReader)
    {
        string? serverError = null;

        try
        {
            string? line;
            while ((line = await currentReader.ReadLineAsync()) != null)
            {
                if (id != connectionId)
                {
                    return;   // this is an old connection; ignore it
                }

                AddChatLine(line);

                if (line.StartsWith("ERROR:"))
                {
                    serverError = line;
                    SetStatus(line, ErrorColor);
                }
            }
        }
        catch (IOException) { }
        catch (SocketException) { }
        catch (ObjectDisposedException) { }

        // Only the current connection may update the window.
        if (id == connectionId && connected)
        {
            SetDisconnectedState(serverError ?? "Disconnected from server");
        }
    }

    private void AddChatLine(string line)
    {
        lstChat.Items.Add(line);
        if (lstChat.Items.Count > 0)
        {
            lstChat.TopIndex = lstChat.Items.Count - 1;   // scroll to the newest line
        }
    }

    // ------------------------------------------------------------------
    // Sending
    // ------------------------------------------------------------------

    private async void txtMessage_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter)
        {
            e.SuppressKeyPress = true;   // stop the "ding" sound
            e.Handled = true;
            await SendCurrentMessageAsync();
        }
    }

    private async Task SendCurrentMessageAsync()
    {
        string text = txtMessage.Text.Trim();

        if (text.Length == 0)
        {
            SetStatus("Type a message first", WarningColor);
            return;
        }
        if (!connected || writer == null)
        {
            SetStatus("Not connected", ErrorColor);
            return;
        }

        try
        {
            await writer.WriteLineAsync(text);
            txtMessage.Clear();
            txtMessage.Focus();
            // Do not add the message here: the server sends it back to everyone,
            // including us.
        }
        catch (Exception)
        {
            SetDisconnectedState("Connection lost");
        }
    }

    // ------------------------------------------------------------------
    // State helpers
    // ------------------------------------------------------------------

    /// <summary>Puts the window back into the "not connected" state. Safe to call twice.</summary>
    private void SetDisconnectedState(string message)
    {
        connected = false;

        try { writer?.Dispose(); } catch { }
        try { reader?.Dispose(); } catch { }
        try { client?.Close(); } catch { }

        writer = null;
        reader = null;
        client = null;

        txtName.Enabled = true;
        txtServerIP.Enabled = true;
        txtMessage.Enabled = false;
        btnSend.Enabled = false;
        btnConnect.Text = "Connect";
        SetStatus(message, message.StartsWith("ERROR:") ? ErrorColor : MutedColor);
    }

    private void SetStatus(string text, Color colour)
    {
        lblStatus.Text = text;
        lblStatus.ForeColor = colour;
    }

    private void MainForm_FormClosing(object? sender, FormClosingEventArgs e)
    {
        if (connected && writer != null)
        {
            try { writer.WriteLine("exit"); } catch { }
        }

        SetDisconnectedState("Disconnected");
    }

    // ------------------------------------------------------------------
    // Owner-drawn chat list (coloured lines)
    // ------------------------------------------------------------------

    private void lstChat_DrawItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= lstChat.Items.Count)
        {
            return;
        }

        e.DrawBackground();

        string text = lstChat.Items[e.Index]?.ToString() ?? "";
        Color colour = TextColor;
        Font font = lstChat.Font;

        if (text.EndsWith("joined.", StringComparison.Ordinal))
        {
            colour = SuccessColor;
        }
        else if (text.EndsWith("left.", StringComparison.Ordinal))
        {
            colour = MutedColor;
            font = italicFont;
        }
        else if (myName.Length > 0 && text.StartsWith(myName + " >>", StringComparison.Ordinal))
        {
            colour = AccentColor;   // my own messages
        }
        else if (text.StartsWith("Online (", StringComparison.Ordinal))
        {
            colour = WarningColor;
        }
        else if (text.StartsWith("ERROR:", StringComparison.Ordinal))
        {
            colour = ErrorColor;
        }

        var bounds = new Rectangle(e.Bounds.Left + 12, e.Bounds.Top,
                                   Math.Max(0, e.Bounds.Width - 16), e.Bounds.Height);

        TextRenderer.DrawText(e.Graphics, text, font, bounds, colour,
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            italicFont.Dispose();
        }
        base.Dispose(disposing);
    }
}
