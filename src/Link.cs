using System;
using System.IO;
using System.Collections.Generic;

namespace KnightTogether;

// Ordered, acknowledged messages over UDP or the Steam messages channel.
// A dropped or repeated datagram must never change the price of an action.
internal sealed class Link
{
    internal const int Signature = 0x484B3103;
    internal const int Limit = 8 * 1024 * 1024;
    internal const int Chunk = 1050, Window = 48;
    internal enum Kind : byte { Hello = 1, Welcome, Join, Ping, Move, Bye, Fragment, Ack }
    private sealed class Frame
    {
        public byte[] Bytes;
        public float Next;
    }

    internal readonly long Token;
    private readonly Action<byte[]> send;
    private readonly Action<byte[]> deliver;
    private readonly Dictionary<int, Frame> outgoing = new();
    private readonly Dictionary<int, byte[]> incoming = new();
    private readonly MemoryStream assembly = new();
    private int head = 1, tail = 1, expected = 1;
    private float lastProgress;
    internal int Backlog => tail - head;

    internal Link(long token, Action<byte[]> send, Action<byte[]> deliver)
    {
        Token = token;
        this.send = send;
        this.deliver = deliver;
    }

    internal static byte[] Packet(Kind kind, long token, Action<BinaryWriter> payload = null)
    {
        using var s = new MemoryStream();
        using var w = new BinaryWriter(s);
        w.Write(Signature);
        w.Write((byte)kind);
        w.Write(token);
        payload?.Invoke(w);
        return s.ToArray();
    }

    internal void Enqueue(byte[] message)
    {
        if (message.Length == 0 || message.Length > Limit || Backlog + (message.Length + Chunk - 1) / Chunk > 10000)
            throw new InvalidDataException("Слишком много данных для синхронизации");
        for (int p = 0; p < message.Length; p += Chunk)
        {
            int length = Math.Min(Chunk, message.Length - p);
            int seq = tail++;
            byte[] data = Packet(Kind.Fragment, Token, w =>
            {
                w.Write(seq);
                w.Write(p + length == message.Length);
                w.Write(message, p, length);
            });
            outgoing.Add(seq, new Frame { Bytes = data });
        }
    }

    internal void Tick(float now)
    {
        if (head == tail || lastProgress == 0) lastProgress = now;
        if (now - lastProgress > 15f) throw new TimeoutException("Нет подтверждения доставки");
        for (int i = head; i < tail && i < head + Window; i++)
        {
            if (!outgoing.TryGetValue(i, out Frame f) || now < f.Next) continue;
            f.Next = now + .18f;
            send(f.Bytes);
        }
    }

    internal void Receive(Kind kind, BinaryReader r, float now)
    {
        int seq = r.ReadInt32();
        if (kind == Kind.Ack)
        {
            if (seq < head || seq >= head + Window || !outgoing.Remove(seq)) return;
            while (head < tail && !outgoing.ContainsKey(head)) head++;
            lastProgress = now;
            return;
        }
        int size = checked((int)(r.BaseStream.Length - r.BaseStream.Position));
        if (kind != Kind.Fragment || size < 2 || size > Chunk + 1 || seq < 1 || seq >= expected + Window) return;
        send(Packet(Kind.Ack, Token, w => w.Write(seq)));
        if (seq < expected || incoming.ContainsKey(seq)) return;
        incoming.Add(seq, r.ReadBytes(size));
        while (incoming.TryGetValue(expected, out byte[] piece))
        {
            incoming.Remove(expected++);
            if (assembly.Length + piece.Length - 1 > Limit) throw new InvalidDataException("Размер сообщения");
            assembly.Write(piece, 1, piece.Length - 1);
            if (piece[0] == 0) continue;
            byte[] message = assembly.ToArray();
            assembly.SetLength(0);
            deliver(message);
        }
    }
}
