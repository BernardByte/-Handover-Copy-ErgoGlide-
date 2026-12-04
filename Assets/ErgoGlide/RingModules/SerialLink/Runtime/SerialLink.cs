using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;
using UnityEngine;

/// <summary>
/// Reads text lines from a COM port (USB or Bluetooth) on a background thread and passes
/// each line, on the main thread, to the handler registered for its first letter.
/// </summary>
[DefaultExecutionOrder(-100)]
public sealed class SerialLink : MonoBehaviour
{
    #region Constants

    const char Separator = ',';
    const int BufferSize = 1024;
    const int RetryDelayMs = 500;
    const uint ReadWaitMs = 100;      // read timeout, so the thread can check for cancellation
    const int JoinWaitMs = 1000;
    const float QuietSeconds = 0.5f;  // no data for this long = disconnected

    const uint GenericRead = 0x80000000;
    const uint OpenExisting = 3;
    const uint BinaryMode = 0x01;  // DCB flag, required by Windows
    const uint DtrEnabled = 0x10;  // DCB flag, the Micro doesn't send anything without DTR
    const uint BaudRate = 115200;  // ignored over native USB, but 1200 would reset the Micro into its bootloader
    const byte ByteSize = 8;

    #endregion

    #region Inspector

    [Tooltip("Windows port name, e.g. COM4. Can be changed during Play.")]
    public string port = "COM4";

    #endregion

    #region Fields

    readonly ConcurrentQueue<string> lines = new ConcurrentQueue<string>();
    readonly Dictionary<char, Action<string[]>> handlers = new Dictionary<char, Action<string[]>>();

    Thread reader;
    CancellationTokenSource stop;
    string openedPort;
    float lastLineTime = float.NegativeInfinity;
    int linesCounted;
    float countEnds;

    #endregion

    #region Properties

    /// <summary>
    /// True while lines are arriving. An open port with no data counts as disconnected.
    /// </summary>
    public bool IsConnected => Time.unscaledTime - lastLineTime < QuietSeconds;

    /// <summary>
    /// Lines received in the last full second.
    /// </summary>
    public int LinesPerSecond { get; private set; }

    #endregion

    #region Public Methods

    /// <summary>
    /// Registers a handler for lines starting with the given letter. It gets the line split at commas.
    /// </summary>
    public void Listen(char letter, Action<string[]> handler)
    {
        handlers[letter] = handler;
    }

    /// <summary>
    /// Parses the integer fields after the letter into values. Returns false on a wrong field count or a bad number.
    /// </summary>
    public static bool TryParse(string[] fields, int[] values)
    {
        if (fields.Length != values.Length + 1)
            return false;

        for (int i = 0; i < values.Length; i++)
        {
            if (!int.TryParse(fields[i + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out values[i]))
                return false;
        }

        return true;
    }

    #endregion

    #region Unity Methods

    // Start rather than Awake, so other scripts can set the port in their Awake
    void Start()
    {
        StartReading();
    }

    // Must close the port, otherwise the next Play gets "access denied"
    void OnDestroy()
    {
        StopReading();
    }

    void Update()
    {
        if (port != openedPort)
        {
            StopReading();
            StartReading();
        }

        while (lines.TryDequeue(out var line))
        {
            linesCounted++;
            lastLineTime = Time.unscaledTime;
            if (handlers.TryGetValue(line[0], out var handler))
                handler(line.Split(Separator));
        }

        if (Time.unscaledTime >= countEnds)
        {
            LinesPerSecond = linesCounted;
            linesCounted = 0;
            countEnds = Time.unscaledTime + 1f;
        }
    }

    #endregion

    #region Reading

    void StartReading()
    {
        openedPort = port;
        string path = @"\\.\" + port;  // needed for COM10 and above
        stop = new CancellationTokenSource();
        var token = stop.Token;
        reader = new Thread(() => ReadLoop(path, token)) { IsBackground = true };
        reader.Start();
    }

    void StopReading()
    {
        stop?.Cancel();

        // Bluetooth ports can block for a few seconds while connecting, the thread closes the port itself afterwards
        reader?.Join(JoinWaitMs);
    }

    void ReadLoop(string path, CancellationToken token)
    {
        var buffer = new byte[BufferSize];
        var text = new StringBuilder();

        while (!token.IsCancellationRequested)
        {
            using var handle = Open(path);
            if (handle == null)
            {
                Thread.Sleep(RetryDelayMs);
                continue;
            }

            text.Clear();

            // ReadFile fails when the cable is unplugged, then the outer loop tries to reopen
            while (!token.IsCancellationRequested && ReadFile(handle, buffer, BufferSize, out uint count, IntPtr.Zero))
            {
                for (int i = 0; i < count; i++)
                {
                    char c = (char)buffer[i];
                    if (c == '\n')
                    {
                        if (text.Length > 0)
                            lines.Enqueue(text.ToString());
                        text.Clear();
                    }
                    else if (c != '\r')
                    {
                        text.Append(c);
                    }
                }
            }
        }
    }

    static SafeFileHandle Open(string path)
    {
        var handle = CreateFile(path, GenericRead, 0, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);
        if (!handle.IsInvalid)
        {
            var state = new Dcb { Length = (uint)Marshal.SizeOf<Dcb>(), BaudRate = BaudRate, Flags = BinaryMode | DtrEnabled, ByteSize = ByteSize };

            // Return as soon as any byte arrives, or after ReadWaitMs if nothing does
            var timeouts = new CommTimeouts { ReadInterval = uint.MaxValue, ReadMultiplier = uint.MaxValue, ReadConstant = ReadWaitMs };

            if (SetCommState(handle, ref state) && SetCommTimeouts(handle, ref timeouts))
                return handle;
        }

        handle.Dispose();
        return null;
    }

    #endregion

    #region Win32

    [StructLayout(LayoutKind.Sequential)]
    struct Dcb
    {
        public uint Length;
        public uint BaudRate;
        public uint Flags;
        public ushort Reserved, XonLimit, XoffLimit;
        public byte ByteSize, Parity, StopBits, XonChar, XoffChar, ErrorChar, EofChar, EventChar;
        public ushort Reserved1;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct CommTimeouts
    {
        public uint ReadInterval, ReadMultiplier, ReadConstant, WriteMultiplier, WriteConstant;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool SetCommState(SafeFileHandle handle, ref Dcb state);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool SetCommTimeouts(SafeFileHandle handle, ref CommTimeouts timeouts);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool ReadFile(SafeFileHandle handle, byte[] buffer, int toRead, out uint read, IntPtr overlapped);

    #endregion
}