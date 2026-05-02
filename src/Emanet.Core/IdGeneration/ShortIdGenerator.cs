using System.Security.Cryptography;
using Emanet.Core.Configuration;
using Microsoft.Extensions.Options;

namespace Emanet.Core.IdGeneration;

public interface IShortIdGenerator
{
    string Next();
}

public sealed class ShortIdGenerator(IOptions<EmanetOptions> options) : IShortIdGenerator
{
    private readonly int _length = options.Value.Id.Length;
    private readonly char[] _alphabet = options.Value.Id.Alphabet.ToCharArray();

    public string Next()
    {
        if (_length <= 0) throw new InvalidOperationException("Id.Length must be > 0");
        if (_alphabet.Length < 2) throw new InvalidOperationException("Id.Alphabet needs at least 2 chars");

        // Rejection sampling so the alphabet's distribution stays uniform
        // when its size doesn't divide 256 evenly.
        Span<char> id = stackalloc char[_length];
        Span<byte> buffer = stackalloc byte[_length * 2];
        var alphabetLen = _alphabet.Length;
        // When alphabetLen divides 256 evenly, threshold stays 256 — keep it as int so
        // the byte cast doesn't wrap to 0 and reject every sample, hanging forever.
        var threshold = 256 - 256 % alphabetLen;

        var written = 0;
        while (written < _length)
        {
            RandomNumberGenerator.Fill(buffer);
            for (var i = 0; i < buffer.Length && written < _length; i++)
            {
                if (buffer[i] >= threshold) continue;
                id[written++] = _alphabet[buffer[i] % alphabetLen];
            }
        }
        return new string(id);
    }
}
