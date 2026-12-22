using Game.Core.Save;
using static Game.Core.Tests.Save.SaveTestData;

namespace Game.Core.Tests.Save;

public class SaveSerializerTests
{
    private const string MinimalJson = """{ "version": 1, "hero": { "level": 1, "experience": 0, "unspentPoints": 0 }, "gold": 0 }""";

    private static void AssertError(string json, SaveError expected, string? messagePart = null)
    {
        SaveResult<SaveData> result = SaveSerializer.TryFromJson(json);

        Assert.False(result.IsSuccess);
        Assert.Null(result.Value);
        Assert.Equal(expected, result.Error);
        Assert.NotEmpty(result.ErrorMessage);
        if (messagePart is not null)
            Assert.Contains(messagePart, result.ErrorMessage);
    }

    [Fact]
    public void ToJson_CamelCaseNames()
    {
        SaveData data = Minimal();
        data.Tiers = new Dictionary<string, int> { ["Level_01"] = 2 };
        data.Equipment = new EquipmentSave { ActiveWeapon = 2 };
        data.Backpack = [ItemSave("sword", 3, 2, ("strength", 1.5f))];
        data.ShopStock = [ItemSave("bow")];

        string json = SaveSerializer.ToJson(data);

        Assert.Contains("\"version\": 2", json);
        Assert.Contains("\"unspentPoints\"", json);
        Assert.Contains("\"activeWeapon\": 2", json);
        Assert.Contains("\"baseId\": \"sword\"", json);
        Assert.Contains("\"affixId\": \"strength\"", json);
        Assert.Contains("\"shopStock\": [", json);
        // Ключи словаря ступеней — Id уровней, политика имён их не трогает.
        Assert.Contains("\"Level_01\": 2", json);
    }

    [Fact]
    public void FromJson_Minimal_OptionalCollectionsMissing()
    {
        SaveResult<SaveData> result = SaveSerializer.TryFromJson(MinimalJson);

        Assert.True(result.IsSuccess, result.ErrorMessage);
        Assert.Null(result.Error);
        Assert.Equal(1, result.Value.Hero!.Level);
        Assert.Null(result.Value.Backpack);
        Assert.Null(result.Value.Tiers);
        Assert.Null(result.Value.Equipment);
        Assert.Null(result.Value.ShopStock);
    }

    [Fact]
    public void FromJson_UnknownFieldsIgnored()
    {
        SaveResult<SaveData> result = SaveSerializer.TryFromJson(
            """{ "version": 1, "hero": { "level": 2, "experience": 5, "unspentPoints": 1, "title": "x" }, "gold": 7, "extra": [1, 2] }""");

        Assert.True(result.IsSuccess, result.ErrorMessage);
        Assert.Equal(7, result.Value.Gold);
    }

    [Fact]
    public void RoundTrip_FloatsExact()
    {
        float[] values = [0.1f, 1f / 3f, 2.5f, -123.456789f, float.MaxValue, float.MinValue, float.Epsilon, 16777217f, 1e-30f, 0f];
        SaveData data = Minimal();
        data.Backpack = values
            .Select((value, i) => new ItemSave { BaseId = "amulet", Level = 1, Rarity = 1, Affixes = [new AffixSave { AffixId = $"a{i}", Value = value }] })
            .ToList();

        SaveResult<SaveData> result = SaveSerializer.TryFromJson(SaveSerializer.ToJson(data));

        Assert.True(result.IsSuccess, result.ErrorMessage);
        float[] read = result.Value.Backpack!.Select(item => item.Affixes![0].Value!.Value).ToArray();
        // Сравнение по битам: так ловится и потеря последнего знака, и -0 вместо 0.
        Assert.Equal(values.Select(BitConverter.SingleToInt32Bits), read.Select(BitConverter.SingleToInt32Bits));
    }

    [Fact]
    public void ToJson_NaN_Throws()
    {
        SaveData data = Minimal();
        data.Backpack = [ItemSave("amulet", 1, 1, ("strength", float.NaN))];

        Assert.Throws<ArgumentException>(() => SaveSerializer.ToJson(data));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{ not json")]
    [InlineData("""{ "version": 1, "hero": { "level": 1, """)]
    [InlineData("[1, 2]")]
    [InlineData("null")]
    [InlineData("42")]
    public void FromJson_BrokenJson_Corrupted(string json)
    {
        AssertError(json, SaveError.Corrupted);
    }

    [Theory]
    [InlineData("""{ "version": 1, "hero": "x", "gold": 0 }""")]
    [InlineData("""{ "version": 1, "hero": { "level": "1", "experience": 0, "unspentPoints": 0 }, "gold": 0 }""")]
    [InlineData("""{ "version": 1, "hero": { "level": 1, "experience": 0, "unspentPoints": 0 }, "gold": 1.5 }""")]
    [InlineData("""{ "version": 1, "hero": { "level": 1, "experience": 0, "unspentPoints": 0 }, "gold": 0, "backpack": {} }""")]
    public void FromJson_WrongFieldType_Corrupted(string json)
    {
        AssertError(json, SaveError.Corrupted);
    }

    [Theory]
    [InlineData("""{ "version": "1" }""")]
    [InlineData("""{ "version": 1.5 }""")]
    [InlineData("""{ "version": 0, "hero": { "level": 1, "experience": 0, "unspentPoints": 0 }, "gold": 0 }""")]
    [InlineData("""{ "version": -3 }""")]
    public void FromJson_BadVersion_Corrupted(string json)
    {
        AssertError(json, SaveError.Corrupted);
    }

    [Theory]
    [InlineData("""{ "version": 3, "hero": { "level": 1, "experience": 0, "unspentPoints": 0 }, "gold": 0 }""")]
    // У новой версии схема может отличаться: поля другого типа не мешают узнать версию.
    [InlineData("""{ "version": 99, "hero": 5, "profiles": [] }""")]
    public void FromJson_NewerVersion_Unsupported(string json)
    {
        AssertError(json, SaveError.UnsupportedVersion);
    }

    [Theory]
    [InlineData("""{ "hero": { "level": 1, "experience": 0, "unspentPoints": 0 }, "gold": 0 }""", "version")]
    [InlineData("""{ "version": null, "gold": 0 }""", "version")]
    [InlineData("""{ "version": 1, "gold": 0 }""", "hero")]
    [InlineData("""{ "version": 1, "hero": { "experience": 0, "unspentPoints": 0 }, "gold": 0 }""", "hero.level")]
    [InlineData("""{ "version": 1, "hero": { "level": 1, "unspentPoints": 0 }, "gold": 0 }""", "hero.experience")]
    [InlineData("""{ "version": 1, "hero": { "level": 1, "experience": 0 }, "gold": 0 }""", "hero.unspentPoints")]
    [InlineData("""{ "version": 1, "hero": { "level": 1, "experience": 0, "unspentPoints": 0 } }""", "gold")]
    public void FromJson_MissingField(string json, string field)
    {
        AssertError(json, SaveError.MissingField, field);
    }

    [Fact]
    public void FromJson_FieldNamesCaseSensitive()
    {
        // Имена полей в camelCase и сравниваются точно: "Version" — это не "version".
        AssertError("""{ "Version": 1 }""", SaveError.MissingField, "version");
    }

    [Fact]
    public void NullArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => SaveSerializer.ToJson(null!));
        Assert.Throws<ArgumentNullException>(() => SaveSerializer.TryFromJson(null!));
    }
}
