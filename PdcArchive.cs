using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;

static class PdcArchive
{
    public const int BlockSize = 256 * 1024;
    public const int MaxThreads = 64;
    private const int MaxCompressedSize = BlockSize * 2;
    private static ReadOnlySpan<byte> Magic => "PDC1"u8;

    public readonly record struct Result(long OriginalBytes, long ArchiveBytes, double Milliseconds, string Hash)
    {
        public double? Reduction => OriginalBytes == 0 ? null : 100 * (1 - (double)ArchiveBytes / OriginalBytes);
    }

    public static Result Compress(string inputPath, string outputPath, int threads)
    {
        var timer = Stopwatch.StartNew();
        using FileStream input = File.OpenRead(inputPath);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        long originalSize = input.Length;
        long archiveSize = 0;
        byte[] digest = [];

        WriteNew(outputPath, output =>
        {
            using var writer = new BinaryWriter(output, System.Text.Encoding.UTF8, leaveOpen: true);
            writer.Write(Magic);
            writer.Write(originalSize);
            writer.Write(BlockSize);

            // Citim un lot de blocuri și le scriem în ordinea inițială.
            int batchSize = Math.Max(12, threads);
            byte[][] blocks = new byte[batchSize][];
            for (long remaining = originalSize; remaining > 0;)
            {
                int count = 0;
                while (count < batchSize && remaining > 0)
                {
                    int size = (int)Math.Min(BlockSize, remaining);
                    var block = new byte[size];
                    input.ReadExactly(block);
                    hash.AppendData(block);
                    blocks[count++] = block;
                    remaining -= size;
                }

                void CompressAt(int index) => blocks[index] = CompressBlock(blocks[index]);

                if (threads == 1)
                {
                    for (int i = 0; i < count; i++)
                        CompressAt(i);
                }
                else
                {
                    Parallel.For(0, count, new ParallelOptions { MaxDegreeOfParallelism = threads }, CompressAt);
                }

                for (int i = 0; i < count; i++)
                {
                    writer.Write(blocks[i].Length);
                    writer.Write(blocks[i]);
                }
            }

            if (input.ReadByte() != -1)
                throw new IOException("Dimensiunea fișierului sursă s-a schimbat.");

            digest = hash.GetHashAndReset();
            writer.Write(digest);
            archiveSize = output.Position;
        });

        return new Result(originalSize, archiveSize, timer.Elapsed.TotalMilliseconds, Convert.ToHexString(digest));
    }

    public static string Decompress(string inputPath, string outputPath)
    {
        using FileStream input = File.OpenRead(inputPath);
        using var reader = new BinaryReader(input);
        if (!reader.ReadBytes(Magic.Length).AsSpan().SequenceEqual(Magic))
            throw new InvalidDataException("Format PDC1 necunoscut.");

        long remaining = reader.ReadInt64();
        if (remaining < 0 || reader.ReadInt32() != BlockSize)
            throw new InvalidDataException("Antet PDC invalid.");

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] digest = [];
        WriteNew(outputPath, output =>
        {
            var buffer = new byte[BlockSize];
            while (remaining > 0)
            {
                int compressedSize = reader.ReadInt32();
                if (compressedSize <= 0 || compressedSize > MaxCompressedSize)
                    throw new InvalidDataException("Dimensiune de bloc invalidă.");

                byte[] compressed = reader.ReadBytes(compressedSize);
                if (compressed.Length != compressedSize)
                    throw new InvalidDataException("Bloc comprimat incomplet.");

                using var block = new MemoryStream(compressed);
                using var gzip = new GZipStream(block, CompressionMode.Decompress);
                int size = (int)Math.Min(remaining, BlockSize);
                Span<byte> data = buffer.AsSpan(0, size);
                gzip.ReadExactly(data);
                if (gzip.ReadByte() != -1)
                    throw new InvalidDataException("Blocul decomprimat este prea mare.");

                hash.AppendData(data);
                output.Write(data);
                remaining -= size;
            }

           
            digest = hash.GetHashAndReset();
            if (!digest.AsSpan().SequenceEqual(reader.ReadBytes(digest.Length)) || input.ReadByte() != -1)
                throw new InvalidDataException("Verificarea SHA-256 a eșuat sau arhiva conține date suplimentare.");
        });

        return Convert.ToHexString(digest);
    }

    private static byte[] CompressBlock(byte[] block)
    {
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.Optimal, leaveOpen: true))
            gzip.Write(block);

        return output.ToArray();
    }

    public static void WriteNew(string path, Action<FileStream> write)
    {
        string destination = Path.GetFullPath(path);
        if (File.Exists(destination) || Directory.Exists(destination))
            throw new IOException($"Destinația există deja: {destination}");

        string temporary = Path.Combine(Path.GetDirectoryName(destination)!, $".{Guid.NewGuid():N}.tmp");
        using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write))
        {
            try
            {
                write(output);
                output.Dispose();
                File.Move(temporary, destination);
            }
            finally
            {
                output.Dispose();
                File.Delete(temporary);
            }
        }
    }
}
