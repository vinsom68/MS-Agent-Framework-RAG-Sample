using System.Security.Cryptography;
using System.Text;

namespace DocumentsRagAgent.Domain;

internal static class ChunkIdGenerator
{
    public static long Create(string sourcePath, int chunkIndex)
    {
        byte[] bytes = Encoding.UTF8.GetBytes($"{sourcePath}:{chunkIndex}");
        byte[] hash = SHA256.HashData(bytes);
        long id = BitConverter.ToInt64(hash, 0) & long.MaxValue;
        return id == 0 ? 1 : id;
    }
}
