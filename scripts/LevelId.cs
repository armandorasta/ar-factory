using ArFactory.Serialization;
using Godot;
using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ArFactory;

[JsonConverter(typeof(LevelIdJsonConverter))]
public readonly record struct LevelId
{
	public static readonly LevelId Invalid = default;
	public static readonly int MinValue = 1000;
	public static readonly int MaxValue = int.MaxValue;

	public static bool IsValidValue(int val) => val >= MinValue;


	public readonly int Value { get; init; }

	public LevelId(int val)
	{
		Debug.Assert(IsValidValue(val));
		Value = val;
	}

	public override readonly string ToString() => Value.ToString();
}

public class LevelIdJsonConverter : JsonConverter<LevelId>
{
	public override LevelId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
	{
		return new(reader.GetInt32());
	}

	public override void Write(Utf8JsonWriter writer, LevelId value, JsonSerializerOptions options)
	{
		writer.WriteNumberValue(value.Value);
	}
}
