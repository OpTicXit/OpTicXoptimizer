using System;

namespace OpTicX.Engine.Overclock.Macm
{
    public interface IMacmView : IDisposable
    {
        int Length { get; }
        int ReadInt32(int offset);
        void WriteInt32(int offset, int value);
        string ReadAnsi(int offset, int max);
    }
}
