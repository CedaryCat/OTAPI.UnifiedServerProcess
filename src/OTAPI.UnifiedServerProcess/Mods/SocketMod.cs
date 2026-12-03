#pragma warning disable CS8321 // Local function is declared but never used
#pragma warning disable CS0436 // Type conflicts with imported type
#nullable disable
using ModFramework;
using System;
using System.Buffers;
using System.Net.Sockets;
using Terraria.Social;

[Modification(ModType.PreWrite, "Add Method to ISocket", ModPriority.Early)]
[MonoMod.MonoModIgnore]
void NetplayConnectionCheck(ModFwModder modder) {
    Console.WriteLine("Added method to ISocket");
}

namespace Terraria.Net.Sockets
{
    public interface ISocket
    {
        [MonoMod.MonoModIgnore]
        void Close();
        [MonoMod.MonoModIgnore]
        void AsyncSend(byte[] data, int offset, int size, SocketSendCallback callback, object state = null);
        void AsyncSendNoCopy(byte[] data, int offset, int size, SocketSendCallback callback, object state = null);
        void AsyncSend(ReadOnlyMemory<byte> data, SocketSendCallback callback, object state = null);
    }
    public class TcpSocket : ISocket
    {
        [MonoMod.MonoModIgnore]
        void ISocket.Close() { }
        [MonoMod.MonoModIgnore]
        void ISocket.AsyncSend(byte[] data, int offset, int size, SocketSendCallback callback, object state) { }
        public TcpClient _connection;
        void ISocket.AsyncSendNoCopy(byte[] data, int offset, int size, SocketSendCallback callback, object state) {
            _connection.GetStream().BeginWrite(data, offset, size, static result => {
                Tuple<TcpSocket, SocketSendCallback, object> tuple = (Tuple<TcpSocket, SocketSendCallback, object>)result.AsyncState;
                try {
                    tuple.Item1._connection.GetStream().EndWrite(result);
                    tuple.Item2(tuple.Item3);
                }
                catch (Exception) {
                    ((ISocket)tuple.Item1).Close();
                }
            }, new Tuple<TcpSocket, SocketSendCallback, object>(this, callback, state));
        }
        void ISocket.AsyncSend(ReadOnlyMemory<byte> data, SocketSendCallback callback, object state) {
            var array = ArrayPool<byte>.Shared.Rent(data.Length);
            data.CopyTo(array);
            _connection.GetStream().BeginWrite(array, 0, data.Length, static result => {
                Tuple<TcpSocket, byte[], SocketSendCallback, object> tuple = (Tuple<TcpSocket, byte[], SocketSendCallback, object>)result.AsyncState;
                try {
                    tuple.Item1._connection.GetStream().EndWrite(result);
                    tuple.Item3(tuple.Item4);
                }
                catch (Exception) {
                    ((ISocket)tuple.Item1).Close();
                }
                finally {
                    ArrayPool<byte>.Shared.Return(tuple.Item2);
                }
            }, new Tuple<TcpSocket, byte[], SocketSendCallback, object>(this, array, callback, state));
        }
    }
    public class SocialSocket : ISocket
    {
        [MonoMod.MonoModIgnore]
        void ISocket.Close() { }
        [MonoMod.MonoModIgnore]
        void ISocket.AsyncSend(byte[] data, int offset, int size, SocketSendCallback callback, object state) { }
        public RemoteAddress _remoteAddress;
        void ISocket.AsyncSendNoCopy(byte[] data, int offset, int size, SocketSendCallback callback, object state) {
            if (offset is not 0) {
                var copy = ArrayPool<byte>.Shared.Rent(size);
                Buffer.BlockCopy(data, offset, copy, 0, size);
                SocialAPI.Network.Send(_remoteAddress, copy, size);
                ArrayPool<byte>.Shared.Return(copy);
                callback.BeginInvoke(state, null, null);
            }
            else {
                SocialAPI.Network.Send(_remoteAddress, data, size);
                callback.BeginInvoke(state, null, null);
            }
        }
        void ISocket.AsyncSend(ReadOnlyMemory<byte> data, SocketSendCallback callback, object state) {
            var copy = ArrayPool<byte>.Shared.Rent(data.Length);
            data.CopyTo(copy);
            SocialAPI.Network.Send(_remoteAddress, copy, data.Length);
            ArrayPool<byte>.Shared.Return(copy);
            callback.BeginInvoke(state, null, null);
        }
    }
    public class GNS_Socket : ISocket
    {
        [MonoMod.MonoModIgnore]
        void ISocket.Close() { }
        [MonoMod.MonoModIgnore]
        void ISocket.AsyncSend(byte[] data, int offset, int size, SocketSendCallback callback, object state) { }
        void ISocket.AsyncSendNoCopy(byte[] data, int offset, int size, SocketSendCallback callback, object state) {
            ((ISocket)this).AsyncSend(data, offset, size, callback, state);
        }
        void ISocket.AsyncSend(ReadOnlyMemory<byte> data, SocketSendCallback callback, object state) {
            var copy = ArrayPool<byte>.Shared.Rent(data.Length);
            int[] returned = new int[1];
            data.CopyTo(copy);
            try {
                ((ISocket)this).AsyncSend(copy, 0, data.Length, static boxed => {
                    var tuple = (Tuple<byte[], SocketSendCallback, object, int[]>)boxed;
                    try {
                        tuple.Item2?.Invoke(tuple.Item3);
                    }
                    finally {
                        if (System.Threading.Interlocked.Exchange(ref tuple.Item4[0], 1) == 0) {
                            ArrayPool<byte>.Shared.Return(tuple.Item1);
                        }
                    }
                }, new Tuple<byte[], SocketSendCallback, object, int[]>(copy, callback, state, returned));
            }
            catch {
                if (System.Threading.Interlocked.Exchange(ref returned[0], 1) == 0) {
                    ArrayPool<byte>.Shared.Return(copy);
                }
                throw;
            }
        }
    }
}
