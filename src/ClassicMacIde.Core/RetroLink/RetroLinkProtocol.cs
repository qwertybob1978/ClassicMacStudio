namespace ClassicMacIde.Core.RetroLink;

/// <summary>
/// RetroLink messages. The framing is that of the MacStudio Serial Agent (MSAG, see docs/serial-agent-protocol.md);
/// protocol version 2 adds the messages from 0x13 and 0x50 up, negotiated in HELLO.
/// </summary>
public enum RetroLinkMessage : byte
{
    Hello = 0x01,
    HelloAck = 0x02,
    PutBegin = 0x10,
    Ready = 0x11,
    PutComplete = 0x12,
    PutData = 0x13,
    PutDataAck = 0x14,
    Run = 0x20,
    RunResult = 0x21,
    DebugRecord = 0x30,
    DebugAck = 0x31,
    Stop = 0x40,
    StopResult = 0x41,
    MemoryRead = 0x50,
    MemoryData = 0x51,
    MemoryWrite = 0x52,
    MemoryAck = 0x53,
    RegistersRead = 0x54,
    Registers = 0x55,
    Execute = 0x56,
    ExecuteResult = 0x57,
    BreakpointSet = 0x58,
    BreakpointAck = 0x59,
    BreakpointClear = 0x5A,
    Resume = 0x5B,
    ConsoleInput = 0x5C,
    ConsoleAck = 0x5D,
    Disconnect = 0x7E,
    Error = 0x7F,
}

/// <summary>What an agent says it can do (HELLO_ACK).</summary>
[Flags]
public enum RetroLinkCapabilities : uint
{
    None = 0,
    Put = 0x0001,
    Run = 0x0002,
    Stop = 0x0004,
    Log = 0x0008,
    MemoryRead = 0x0010,
    MemoryWrite = 0x0020,
    Registers = 0x0040,
    Breakpoints = 0x0080,
    Execute = 0x0100,
    Console = 0x0200,

    /// <summary>Files travel in PUT_DATA frames (protocol 2); without it, PUT uses XMODEM-CRC.</summary>
    ChunkedPut = 0x0400,
}

public enum RetroLinkResult : byte
{
    Ok = 0,
    Invalid = 1,
    Unsupported = 2,
    Failed = 3,
    NoSpace = 4,
    Busy = 5,
    BadCrc = 6,
    NotFound = 7,
}

public enum RetroLinkStop : byte
{
    Returned = 0,
    Breakpoint = 1,
    Failed = 2,
}

public sealed record RetroLinkAgentInfo(
    byte ProtocolVersion,
    string AgentVersion,
    ushort Machine,
    RetroLinkCapabilities Capabilities,
    uint FreeBytes,
    uint BaudFlags,
    int MaximumPayload,
    string Name)
{
    public bool Has(RetroLinkCapabilities capability) => (Capabilities & capability) == capability;
}

public sealed record RetroLinkLogRecord(uint Sequence, byte Severity, string Text);

public sealed record RetroLinkRegister(string Name, uint Value);

public sealed record RetroLinkExecution(RetroLinkStop Stop, uint Address);

/// <summary>The agent answered, but refused or failed the request.</summary>
public sealed class RetroLinkException(string message, int code = 0) : IOException(message)
{
    public int Code { get; } = code;
}
