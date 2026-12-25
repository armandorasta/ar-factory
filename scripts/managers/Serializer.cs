using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;

namespace ArFactory.Serialization;

public class Serializer
{
	private static readonly JsonSerializerOptions sc_Options = CreateOptions();

	private static JsonSerializerOptions CreateOptions()
	{
		var options = new JsonSerializerOptions
		{
			IncludeFields = true,
			WriteIndented = true,
		};

		// foreach (var tp in Assembly.GetExecutingAssembly().GetTypes())
		// {
		// 	if (tp.Namespace != "ArFactory.Serialization")
		// 	{
		// 		continue;
		// 	}

		// 	if (typeof(JsonConverter).IsAssignableFrom(tp))
		// 	{
		// 		var converter = (JsonConverter)Activator.CreateInstance(tp)!;
		// 		options.Converters.Add(converter);
		// 	}
		// }
		return options;
	}

	public static string Serialize<T>(T obj)
		=> JsonSerializer.Serialize<T>(obj, sc_Options);
	public static T? Deserialize<T>(string infoStr)
		=> JsonSerializer.Deserialize<T>(infoStr, sc_Options);
	public static bool TryDeserialize<T>(string infoStr, out T? outVal)
	{
		try
		{
			outVal = JsonSerializer.Deserialize<T>(infoStr, sc_Options);
			return true;
		}
		catch (JsonException ex)
		{
			outVal = default;
			Debug.PrintWarning($"Deseriliazation of type {nameof(T)} failed, message: {ex.Message}");
			return false;
		}
	}

	public static JsonElement SerializeToElement<T>(T obj)
		=> JsonSerializer.SerializeToElement<T>(obj, sc_Options);
	public static T? Deserialize<T>(JsonElement elem)
		=> JsonSerializer.Deserialize<T>(elem, sc_Options);

	public static void DeserializeUnit(string typeName, JsonElement elem, UnitManager uniMan)
	{
		switch (typeName)
		{
			case nameof(UNBin):
				{
					var data = Debug.AsNonNull(Deserialize<UNBinSerializationData>(elem));
					var u = uniMan.PlaceBin(data.GL);
					u.DeserializeAfterReady(data);
					break;
				}
			case nameof(UNCloner):
				{
					var data = Debug.AsNonNull(Deserialize<UNClonerSerializationData>(elem));
					var u = uniMan.PlaceCloner(data.GL, data.Dir, data.Rate);
					u.DeserializeAfterReady(data);
					break;
				}
			case nameof(UNSlider):
				{
					var data = Debug.AsNonNull(Deserialize<UNSliderSerializationData>(elem));
					var u = uniMan.PlaceSlider(data.GL, data.Dir, data.Rate);
					u.DeserializeAfterReady(data);
					break;
				}
			case nameof(UNUpdater):
				{
					var data = Debug.AsNonNull(Deserialize<UNUpdaterSerializationData>(elem));
					var u = uniMan.PlaceUpdater(data.GL, data.Dir, data.Rate, data.UpType);
					u.DeserializeAfterReady(data);
					break;
				}
			case nameof(UNSupplier):
				{
					var data = Debug.AsNonNull(Deserialize<UNSupplierSerializationData>(elem));
					var u = uniMan.PlaceSupplier(data.GL, data.Dir, data.Rate, data.Sequence!);
					u.DeserializeAfterReady(data);
					break;
				}
			case nameof(UNDemander):
				{
					var data = Debug.AsNonNull(Deserialize<UNDemanderSerializationData>(elem));
					var u = uniMan.PlaceDemander(data.GL, data.Dir, data.Sequence!);
					u.DeserializeAfterReady(data);
					break;
				}
			case nameof(UNBranch):
				{
					var data = Debug.AsNonNull(Deserialize<UNBranchSerializationData>(elem));
					var u = uniMan.PlaceBranch(data.GL, data.Dir, data.Rate, data.Check, data.CmpValue);
					u.DeserializeAfterReady(data);
					break;
				}
			case nameof(UNCombiner):
				{
					var data = Debug.AsNonNull(Deserialize<UNCombinerSerializationData>(elem));
					var u = uniMan.PlaceCombiner(data.GL, data.Dir, data.Rate, data.Operation);
					u.DeserializeAfterReady(data);
					break;
				}
			default:
				throw new NotImplementedException($"Forgot to add deserialization code for {typeName}");
		}
	}

	public static JsonElement SerializeUnitExtensionToElement(UnitManager.UnitExtension ue) => ue.SerializeToElement();
	public static void DeserializeUnitExtension(string typeName, JsonElement elem, UnitManager uniMan)
	{
		switch (typeName)
		{
			case nameof(UnitManager.UERuntimeLock):
				{
					var (data, parent) = DeserializeUnitExtensionBase<UERuntimeLockSerializationData>(elem, uniMan);
					uniMan.AttachExtension(new UnitManager.UERuntimeLock(parent));
					break;
				}
			case nameof(UnitManager.UEDirectionToggle):
				{
					var (data, parent) = DeserializeUnitExtensionBase<UEDirectionToggleSerializationData>(elem, uniMan);
					uniMan.AttachExtension(new UnitManager.UEDirectionToggle(parent, data.Kind));
					break;
				}
			case nameof(UnitManager.UEConnector):
				{
					var (data, parent) = DeserializeUnitExtensionBase<UEConnectorSerializationData>(elem, uniMan);
					var partnerUnit = uniMan.GetUnit(data.PartnerGL);
					Debug.Assert(parent is not null);
					uniMan.AttachExtension(new UnitManager.UEConnector(parent, partnerUnit!));
					break;
				}
			case nameof(UnitManager.UETeleporter):
				{
					var (data, parent) = DeserializeUnitExtensionBase<UETeleporterInputSerializationData>(elem, uniMan);
					var partnerUnit = Debug.AsNonNull(uniMan.GetUnit<UNSlider>(data.OutputGL));
					uniMan.AttachExtension(new UnitManager.UETeleporter((UNSlider)parent, partnerUnit, data.Delay));
					break;
				}
			default:
				throw new NotImplementedException($"Forgot to add deserialization code for {typeName}");
		}
	}

	private static (TData, Unit) DeserializeUnitExtensionBase<TData>(JsonElement elem, UnitManager uniMan)
		where TData : UnitExtensionSerializationData
	{
		var data = Debug.AsNonNull(Deserialize<TData>(elem));
		return (data, Debug.AsNonNull(uniMan.GetUnit(data.ParentGL)));
	}
}

#region .Unit

public record UnitSerializationData
{
	[JsonInclude] public Vector2I GL;
	[JsonInclude] public Direction Dir;
	[JsonInclude] public int Rate;
	[JsonInclude] public bool IsLocked;
}

public record UNBinSerializationData : UnitSerializationData { }
public record UNSliderSerializationData : UnitSerializationData { }
public record UNClonerSerializationData : UnitSerializationData { }

public record UNUpdaterSerializationData : UnitSerializationData
{
	[JsonInclude] public UNUpdater.UpdateType UpType;
}

public record UNSupplierSerializationData : UnitSerializationData
{
	[JsonInclude] public int[]? Sequence;
}

public record UNDemanderSerializationData : UnitSerializationData
{
	[JsonInclude] public int[]? Sequence;
}

public record UNBranchSerializationData : UnitSerializationData
{
	[JsonInclude] public CmdIf.CheckType Check;
	[JsonInclude] public int CmpValue;
}

public record UNCombinerSerializationData : UnitSerializationData
{
	[JsonInclude] public BinaryOperation Operation;
}

#endregion // .Unit
#region .UnitExtension

public record UnitExtensionSerializationData
{
	[JsonInclude] public Vector2I ParentGL;
}

public record UERuntimeLockSerializationData : UnitExtensionSerializationData { }
public record UEDirectionToggleSerializationData : UnitExtensionSerializationData
{
	[JsonInclude] public UnitManager.UEDirectionToggle.Kind Kind;
}
public record UEConnectorSerializationData : UnitExtensionSerializationData
{
	[JsonInclude] public Vector2I PartnerGL;
}
public record UETeleporterInputSerializationData : UnitExtensionSerializationData
{
	[JsonInclude] public Vector2I OutputGL;
	[JsonInclude] public int Delay;
}

#endregion // .UnitExtension
#region .Other

public record struct UnitRestrictionSerializationInfo(Vector2I GL, LevelEditor.UnitRestriction Restr);

/// <summary>
/// This contains the things the dev has added and nothing by the user, a fresh copy of the level you might call it.
/// Used by the game whenever you want to start your solution over.
/// </summary>
public record LevelSerializationData
{
	/// <summary>
	/// Used to match with valid saves, depends on the content of the level.
	/// </summary>
	[JsonInclude] public required string Hash;
	/// <summary>
	/// Version of the game itself.
	/// </summary>
	[JsonInclude] public required int Version;
	/// <summary>
	/// Name of the level.
	/// </summary>
	[JsonInclude] public required string Name;
	[JsonInclude] public required bool IsVerified;
	/// <summary>
	/// Units player can use in the solution.
	/// </summary>
	[JsonInclude] public required List<UnitTypeId> AvailableUnits = [];
	/// <summary>
	/// Units with restrictions on deletion and moving...
	/// </summary>
	[JsonInclude] public required List<UnitRestrictionSerializationInfo> UnitRestrs = [];
	[JsonInclude] public required JsonElement WorldElem;
	[JsonInclude] public required JsonElement UniManElem;
}

/// < summary> 
/// This contains info related to the solution of the user in certain level.
/// This here cannot be loaded by the dev editor.
/// </summary>
public record LevelProgressSerializationData
{
	/// <summary>
	/// Used to match with valid saves, depends on the content of the level.
	/// </summary>
	[JsonInclude] public required string Hash;
	/// <summary>
	/// Version of the game itself.
	/// </summary>
	[JsonInclude] public required int Version;
	/// <summary>
	/// Name of the level.
	/// </summary>
	[JsonInclude] public required string Name;
	[JsonInclude] public required bool IsPassed;
	/// <summary>
	/// Units with restrictions on deletion and moving...
	/// </summary>
	[JsonInclude] public required List<UnitRestrictionSerializationInfo> UnitRestrs = [];
	[JsonInclude] public required JsonElement WorldElem;
	[JsonInclude] public required JsonElement UniManElem;
}

#endregion