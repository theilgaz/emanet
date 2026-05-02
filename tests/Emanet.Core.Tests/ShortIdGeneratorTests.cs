using Emanet.Core.Configuration;
using Emanet.Core.IdGeneration;
using Microsoft.Extensions.Options;

namespace Emanet.Core.Tests;

public class ShortIdGeneratorTests
{
    [Fact]
    public void Next_ProducesIdsOfConfiguredLengthFromAlphabet()
    {
        var options = Options.Create(new EmanetOptions { Id = new IdOptions { Length = 8, Alphabet = "abc23" } });
        var gen = new ShortIdGenerator(options);

        for (var i = 0; i < 200; i++)
        {
            var id = gen.Next();
            Assert.Equal(8, id.Length);
            Assert.All(id, ch => Assert.Contains(ch, "abc23"));
        }
    }

    [Fact]
    public void Next_DistinctOverMany()
    {
        var options = Options.Create(new EmanetOptions());
        var gen = new ShortIdGenerator(options);
        var ids = new HashSet<string>();
        for (var i = 0; i < 5_000; i++) Assert.True(ids.Add(gen.Next()), "duplicate id");
    }
}
