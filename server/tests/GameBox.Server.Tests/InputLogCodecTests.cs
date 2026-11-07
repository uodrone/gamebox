using GameBox.Games.SnowCraft.Tests;
using GameBox.Server.Features.Results.Services;

namespace GameBox.Server.Tests;

public sealed class InputLogCodecTests
{
    [Fact]
    public void Лог_из_векторов_восстанавливается_без_потерь_и_сжимается()
    {
        foreach (var v in VectorFile.All.Where(v => v.Log.Count > 0))
        {
            var rows = v.Log.Select(r => r.ToArray()).ToList();
            var packed = InputLogCodec.Encode(rows);
            var back = InputLogCodec.Decode(packed);
            Assert.Equal(rows.Count, back.Count);
            for (var i = 0; i < rows.Count; i++) Assert.Equal(rows[i], back[i]);
            var json = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(rows).Length;
            Assert.True(packed.Length * 4 < json, $"{v.Name}: {packed.Length} байт против {json} в JSON");
        }
    }

    [Fact]
    public void Повреждённые_данные_дают_ошибку()
    {
        Assert.ThrowsAny<Exception>(() => InputLogCodec.Decode([1, 2, 3]));
    }
}
