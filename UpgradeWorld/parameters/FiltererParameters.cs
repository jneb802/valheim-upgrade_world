using System;
using System.Collections.Generic;
using System.Linq;
using Service;
using UnityEngine;
namespace UpgradeWorld;

public enum TargetZones
{
  Generated,
  Ungenerated,
  All
}
public class FiltererParameters
{
  public HashSet<Heightmap.Biome> Biomes = [];
  public HashSet<string> AltBiomes = [];
  public Heightmap.Biome BiomeMask = (Heightmap.Biome)(-1);
  public int Limit = 0;
  public bool NoEdges = false;
  public bool Start = false;
  public Vector2? Pos = null;
  public Vector2s? Zone = null;
  public float MinDistance = 0f;
  public float MaxDistance = 0f;
  public float Chance = 1f;
  public float Amount = 1f;
  public float TerrainReset = 0f;
  public float? ObjectReset;
  public int SafeZones = Settings.SafeZoneSize;
  public int TerrainSafeZones = 0;
  public HashSet<WorldQuadrant> Quadrants = [];
  public List<string> InvalidQuadrants = [];
  public HashSet<string> LocationIds = [];
  public HashSet<string> ExcludedLocationIds = [];
  private List<string> InvalidExcludedLocations = [];
  public TargetZones TargetZones = TargetZones.Generated;
  public Minimap.PinType? Pin;
  public bool? Explored;
  public List<string> Unhandled = [];
  private readonly bool HasLocationFilter;
  public bool IsBiomeValid(Heightmap.Biome biome) => Biomes.Count() == 0 || Biomes.Contains(biome);
  public bool IsBiomeValid(Vector3 pos) => IsBiomeValid(WorldGenerator.instance.GetBiome(pos));
  public bool IsBiomeValid(Vector2 pos) => IsBiomeValid(WorldGenerator.instance.GetBiome(pos.x, pos.y));

  public FiltererParameters(FiltererParameters pars)
  {
    Biomes = pars.Biomes;
    AltBiomes = pars.AltBiomes;
    Limit = pars.Limit;
    Pin = pars.Pin;
    LocationIds = pars.LocationIds;
    ExcludedLocationIds = pars.ExcludedLocationIds;
    InvalidExcludedLocations = pars.InvalidExcludedLocations;
    HasLocationFilter = pars.HasLocationFilter;
    BiomeMask = pars.BiomeMask;
    NoEdges = pars.NoEdges;
    Start = pars.Start;
    Pos = pars.Pos;
    Zone = pars.Zone;
    MinDistance = pars.MinDistance;
    MaxDistance = pars.MaxDistance;
    Chance = pars.Chance;
    Amount = pars.Amount;
    SafeZones = pars.SafeZones;
    TerrainSafeZones = pars.TerrainSafeZones;
    Quadrants = pars.Quadrants;
    InvalidQuadrants = pars.InvalidQuadrants;
    TargetZones = pars.TargetZones;
    Explored = pars.Explored;
    Unhandled = pars.Unhandled;
    ObjectReset = pars.ObjectReset;
    TerrainReset = pars.TerrainReset;

  }
  public FiltererParameters(Terminal.ConsoleEventArgs args)
  {
    foreach (var par in args.Args.Skip(1).ToArray())
    {
      var split = par.Split('=');
      var name = split[0].ToLower();
      if (split.Length > 1)
      {
        var value = split[1];
        if (name == "safezones") SafeZones = Parse.Int(value, 2);
        else if (name == "terrainsafezones") TerrainSafeZones = Parse.Int(value, 0);
        else if (name == "limit") Limit = Parse.Int(value, 0);
        else if (name == "pos") Pos = Parse.Pos(value);
        else if (name == "zone") Zone = Parse.Zone(value);
        else if (name == "min" || name == "mindistance") MinDistance = Parse.Float(value);
        else if (name == "max" || name == "maxdistance") MaxDistance = Parse.Float(value);
        else if (name == "chance") Chance = Parse.Float(value);
        else if (name == "amount") Amount = Parse.Float(value);
        else if (name == "terrain") TerrainReset = Parse.Float(value);
        else if (name == "clear") ObjectReset = Parse.Float(value);
        else if (name == "distance")
        {
          var distance = Parse.FloatRange(value);
          MinDistance = distance.Min;
          MaxDistance = distance.Max;
        }
        else if (name == "pin" && Enum.TryParse(value, true, out Minimap.PinType pin) && Enum.IsDefined(typeof(Minimap.PinType), pin)) Pin = pin;
        else if (name == "biomes") Biomes = Parse.Biomes(value);
        else if (name == "quadrant" || name == "quadrants")
        {
          foreach (string quadrantValue in value.Split(','))
          {
            if (QuadrantFilterer.TryParse(quadrantValue, out WorldQuadrant quadrant)) Quadrants.Add(quadrant);
            else InvalidQuadrants.Add(quadrantValue);
          }
        }
        else if (name == "altbiomes") AltBiomes = [.. value.Split(',')];
        else if (name == "locations")
        {
          HasLocationFilter = true;
          LocationIds = LocationOperation.Ids(value.Split(','), []);
        }
        else if (name == "excludelocations")
        {
          foreach (string pattern in value.Split(',').Select(value => value.Trim()))
          {
            HashSet<string> matches = pattern.Length == 0 ? [] : LocationOperation.Ids([pattern], []);
            if (matches.Count == 0) InvalidExcludedLocations.Add(pattern.Length == 0 ? "<empty>" : pattern);
            ExcludedLocationIds.UnionWith(matches);
          }
        }
        else Unhandled.Add(par);
      }
      else if (name == "noedges") NoEdges = true;
      else if (name == "start") Start = true;
      else if (name == "pin") Pin = Minimap.PinType.Icon3;
      else if (name == "pos")
      {
        var player = Helper.GetPlayerPosition();
        Pos = new(player.x, player.z);
      }
      else if (name == "zone") Zone = Helper.GetPlayerZone();
      else if (name == "force")
      {
        SafeZones = 0;
        TerrainSafeZones = 0;
      }
      else Unhandled.Add(par);
    }
    if (Chance > 1f) Chance /= 100f;
    if (!Zone.HasValue && !Pos.HasValue)
      Pos = new(0, 0);

    if (Biomes.Count() > 0)
      BiomeMask = Biomes.Aggregate((mask, biome) => mask | biome);
  }
  public virtual bool Valid(Terminal terminal)
  {
    if (InvalidExcludedLocations.Count > 0)
    {
      Helper.Print(terminal, "Error: No locations matched excludeLocations: " + string.Join(", ", InvalidExcludedLocations) + ".");
      return false;
    }
    if (InvalidQuadrants.Count > 0)
    {
      Helper.Print(terminal, "Error: Invalid quadrants " + string.Join(", ", InvalidQuadrants) + ". Use northeast, northwest, southeast, or southwest.");
      return false;
    }
    if (HasLocationFilter && LocationIds.Count == 0)
    {
      Helper.Print(terminal, "Error: No locations matched the locations filter.");
      return false;
    }
    if (Unhandled.Count() > 0)
    {
      Helper.Print(terminal, "Error: Unhandled parameters " + string.Join(", ", Unhandled));
      return false;
    }
    if (Zone.HasValue && Pos.HasValue)
    {
      Helper.Print(terminal, "Error: <color=yellow>pos</color> and <color=yellow>zone</color> can't be used at the same time.");
      return false;
    }
    if (Biomes.Contains(Heightmap.Biome.None))
    {
      Helper.Print(terminal, "Error: Invalid biomes.");
      return false;
    }
    if (!Zone.HasValue && !Pos.HasValue)
    {
      Helper.Print(terminal, "Error: Position or zone is not defined.");
      return false;
    }
    return true;
  }

  public bool FilterPosition(Vector3 pos)
  {
    if (Biomes.Count() > 0 && !IsBiomeValid(pos)) return false;
    if (NoEdges && WorldGenerator.instance.GetBiomeArea(pos) != Heightmap.BiomeArea.Median) return false;
    if (Zone.HasValue)
    {
      var zone = Zone.Value;
      var min = (int)MinDistance;
      var max = (int)MaxDistance;
      if (!Zones.IsWithin(zone, ZoneSystem.GetZone(pos), min, max)) return false;
    }
    else if (Pos.HasValue)
    {
      Vector3 position = new(Pos.Value.x, 0, Pos.Value.y);
      if (MinDistance > 0 && Utils.DistanceXZ(pos, position) < MinDistance) return false;
      if (MaxDistance > 0 && Utils.DistanceXZ(pos, position) > MaxDistance) return false;
    }
    if (Quadrants.Count > 0)
    {
      Vector2 center = GetCenter();
      if (!Quadrants.Contains(QuadrantFilterer.GetQuadrant(new Vector2(pos.x, pos.z), center))) return false;
    }
    if (LocationIds.Count > 0)
    {
      var zone = ZoneSystem.GetZone(pos);
      var zs = ZoneSystem.instance;
      if (!zs.m_locationInstances.TryGetValue(zone, out var location) || !LocationIds.Contains(Helper.LocationName(location.m_location)))
        return false;
    }
    if (IsLocationExcluded(ZoneSystem.GetZone(pos))) return false;
    return true;
  }
  public bool IsLocationExcluded(Vector2s zone) => ExcludedLocationIds.Count > 0 &&
    ZoneSystem.instance.m_locationInstances.TryGetValue(zone, out ZoneSystem.LocationInstance location) &&
    ExcludedLocationIds.Contains(Helper.LocationName(location.m_location));
  public virtual IEnumerable<ZDO> FilterZdos(IEnumerable<ZDO> zdos) => zdos
    .Where(zdo => FilterPosition(zdo.GetPosition()) && Roll());

  public IEnumerable<ZDO> LimitZdos(IEnumerable<ZDO> zdos) => LimitResults(zdos, zdo => zdo.GetPosition());

  internal IEnumerable<T> LimitResults<T>(IEnumerable<T> results, Func<T, Vector3> getPosition)
  {
    if (Limit <= 0) return results;
    Vector3 pos = Pos.HasValue ? new(Pos.Value.x, 0, Pos.Value.y) : Zone.HasValue ? ZoneSystem.GetZonePos(Zone.Value) : Vector3.zero;
    return results.OrderBy(result => Utils.DistanceXZ(getPosition(result), pos)).Take(Limit);
  }
  public virtual IEnumerable<ZoneSystem.LocationInstance> FilterLocations(IEnumerable<ZoneSystem.LocationInstance> locations) => locations.Where(location => FilterPosition(location.m_position));

  public Vector2 GetCenter()
  {
    if (Zone.HasValue)
    {
      Vector3 zoneCenter = ZoneSystem.GetZonePos(Zone.Value);
      return new Vector2(zoneCenter.x, zoneCenter.z);
    }
    return Pos ?? Vector2.zero;
  }

  internal float ObjectRadius(ZoneSystem.ZoneLocation location) => ObjectReset ?? location.m_exteriorRadius;
  internal float TerrainRadius(ZoneSystem.ZoneLocation location) => TerrainReset == 0f ? location.m_exteriorRadius : TerrainReset;

  internal Vector2s[] FilterAltBiomes(Vector2s[] zones)
  {
    if (AltBiomes.Count == 0) return zones;
    List<string> messages = [];
    return new AltBiomeFilterer(AltBiomes).FilterZones(zones, ref messages);
  }

  /// <summary>Selects locations by id (all if empty), separating the ones protected by player bases.</summary>
  internal (List<ZoneSystem.LocationInstance> Included, List<ZoneSystem.LocationInstance> Skipped) SelectLocations(IEnumerable<string> ids)
  {
    var filter = ids.ToHashSet();
    var locations = FilterLocations(ZoneSystem.instance.m_locationInstances.Values)
      .Where(location => Helper.LocationName(location.m_location) is { Length: > 0 } name && (filter.Count == 0 || filter.Contains(name))).ToList();
    var protectedZones = PlayerBaseFilterer.Find(SafeZones);
    var skipped = locations.Where(location => protectedZones.Contains(ZoneSystem.GetZone(location.m_position))).ToList();
    locations.RemoveAll(skipped.Contains);
    return (locations, skipped);
  }

  public static string ZonesText(bool? explored) => explored switch
  {
    true => "explored zones",
    false => "unexplored zones",
    _ => "zones"
  };
  public string Print(string operation)
  {
    var str = operation + " ";
    if (Biomes.Count > 0)
    {
      str += string.Join(", ", Biomes.Select(biome => Enum.GetName(typeof(Heightmap.Biome), biome)));
      if (NoEdges)
        str += " (excluding biome edges)";
    }
    else
      str += ZonesText(Explored);
    if (MinDistance > 0 || MaxDistance > 0)
    {
      if (Zone.HasValue)
      {
        if (MinDistance > 0) str += " more than " + (MinDistance - 1);
        if (MinDistance > 0 && MaxDistance > 0) str += " and";
        if (MaxDistance > 0) str += " less than " + (MaxDistance + 1);
        str += " zones";
      }
      else
      {
        if (MinDistance > 0) str += " more than " + MinDistance;
        if (MinDistance > 0 && MaxDistance > 0) str += " and";
        if (MaxDistance > 0) str += " less than " + MaxDistance;
        str += " meters";
      }
      str += " away from the ";
      if (Zone.HasValue)
        str += "zone " + Zone.Value.x + "," + Zone.Value.y;
      else if (Pos.HasValue && Pos.Value.x == 0 && Pos.Value.y == 0)
        str += "world center";
      else if (Pos.HasValue && Pos.Value.x == Helper.GetPlayerPosition().x && Pos.Value.y == Helper.GetPlayerPosition().z)
        str += "player";
      else if (Pos.HasValue)
        str += "coordinates " + Pos.Value.x + "," + Pos.Value.y;
    }
    else if (Zone.HasValue)
      str += " at index " + Zone.Value.x + "," + Zone.Value.y;
    if (Quadrants.Count > 0)
      str += " in the " + string.Join(", ", Quadrants.Select(QuadrantName).OrderBy(name => name)) + (Quadrants.Count == 1 ? " quadrant" : " quadrants");
    var size = 1 + (SafeZones - 1) * 2;
    if (SafeZones <= 0)
      str += ". No player base detection.";
    else
      str += ". Player base detection (" + size + "x" + size + " safe zones).";
    if (TerrainSafeZones > 0)
    {
      int terrainSize = 1 + (TerrainSafeZones - 1) * 2;
      str += " Terrain modification protection (" + terrainSize + "x" + terrainSize + " safe zones).";
    }
    if (LocationIds.Count > 0)
      str += "\nOnly locations" + LocationOperation.IdString(LocationIds);
    if (ExcludedLocationIds.Count > 0)
      str += "\nExcluded locations" + LocationOperation.IdString(ExcludedLocationIds);
    return str;
  }
  private static readonly string[] CommonNames = ["pos", "zone", "min", "minDistance", "max", "maxDistance", "distance", "biomes", "quadrant", "excludeLocations"];
  private static readonly string[] OptionalNames = ["pos", "zone", "pin"];
  public static readonly string[] CleanNames = ["limit", "locations", "chance", "start", "pin", "noEdges"];
  public static readonly string[] ResetNames = ["altbiomes", "locations", "safeZones", "terrainSafeZones", "chance", "terrain", "clear", "start", "force", "pin", "noEdges"];
  public static void Register(string command, Dictionary<string, Func<int, List<string>?>> named, Func<List<string>>? first = null)
  {
    var parameters = GetParameters(named);
    CommandWrapper.Register(command, index => first != null && index == 0 ? first() : parameters, named);
  }
  public static List<string> GetParameters(Dictionary<string, Func<int, List<string>?>> named) =>
    [.. named.Keys.Concat(OptionalNames.Where(named.ContainsKey).Select(name => name + "=")).OrderBy(name => name)];
  public static Dictionary<string, Func<int, List<string>?>> GetAutoComplete(params string[] names) => Filter(CreateAutoComplete(), names);
  protected static Dictionary<string, Func<int, List<string>?>> Filter(Dictionary<string, Func<int, List<string>?>> autoComplete, string[] names) =>
    CommonNames.Concat(names).ToDictionary(name => name, name => autoComplete[name]);
  protected static Dictionary<string, Func<int, List<string>?>> CreateAutoComplete()
  {
    return new() {
      { "pos", index => CommandWrapper.XZ("pos", "Coordinates for the center point. If not given, world center is used. Use without = to center on the player", index)},
      { "limit", index => index == 0 ? CommandWrapper.Info("limit=<color=yellow>amount</color> | Limits the amount of objects.") : null },
      { "zone", index => CommandWrapper.XZ("zone" , "Indices for the center zone. Use without = to center on the player's zone", index) },
      { "altbiomes", index => AltBiomeList.m_altBiomes.Select(biome => biome.m_name).ToList() },
      { "biomes", index => Enum.GetNames(typeof(Heightmap.Biome)).Where(name => name != "None").ToList() },
      { "locations", index => LocationOperation.AllIds() },
      { "excludeLocations", index => LocationOperation.AllIds() },
      { "quadrant", index => index == 0 ? ["northeast", "northwest", "southeast", "southwest"] : null },
      { "min", index => index == 0 ? CommandWrapper.Info("min=<color=yellow>meters or zones</color> | Minimum distance from the center point / zone.") : null },
      { "minDistance", index => index == 0 ? CommandWrapper.Info("minDistance=<color=yellow>meters or zones</color> | Minimum distance from the center point / zone.") : null },
      { "max", index => index == 0 ? CommandWrapper.Info("max=<color=yellow>meters or zones</color> | Maximum distance from the center point / zone.") : null },
      { "maxDistance", index => index == 0 ? CommandWrapper.Info("maxDistance=<color=yellow>meters or zones</color> | Maximum distance from the center point / zone.") : null },
      { "safeZones", index => index == 0 ? CommandWrapper.Info("safeZones=<color=yellow>amount</color> | The size of protected areas around player base structures in zones (0 disables, 1 is one zone, 2 is 3x3 zones).") : null },
      { "terrainSafeZones", index => index == 0 ? CommandWrapper.Info("terrainSafeZones=<color=yellow>amount</color> | The size of protected areas around terrain modifications in zones (0 disables, 1 is one zone, 2 is 3x3 zones).") : null },
      { "chance", index => index == 0 ? CommandWrapper.Info("chance=<color=yellow>percentage</color> (from 0 to 100) | The chance of a single operation being done. Values up to 1 are fractions.") : null },
      { "amount", index => index == 0 ? CommandWrapper.Info("amount=<color=yellow>number</color> | Added to the vegetation amounts. When removing, chance of each object being removed (from 0 to 1).") : null },
      { "terrain", index => index == 0 ? CommandWrapper.Info("terrain=<color=yellow>meters</color> | Radius of reset terrain.") : null },
      { "clear", index => index == 0 ? CommandWrapper.Info("clear=<color=yellow>meters</color> | Overrides the radius of removed objects.") : null },
      { "start", index => CommandWrapper.Flag("start", "Starts the operation instantly") },
      { "force", index => CommandWrapper.Flag("force", "Disables the player base and terrain modification detection") },
      { "pin", index => Enum.GetNames(typeof(Minimap.PinType)).ToList() },
      { "noEdges", index => CommandWrapper.Flag("noEdges", "Excludes zones with multiple biomes") },
      { "distance", index => index == 0 ? CommandWrapper.Info("distance=<color=yellow>min-max</color> | Minimum and maximum distance from the center point / zone.") : null }
    };
  }
  public static System.Random random = new();
  public bool Roll() => Chance >= 1f || random.NextDouble() < Chance;
  public bool RollAmount() => Amount >= 1f || random.NextDouble() < Amount;

  private static string QuadrantName(WorldQuadrant quadrant) => quadrant switch
  {
    WorldQuadrant.NorthEast => "northeast",
    WorldQuadrant.NorthWest => "northwest",
    WorldQuadrant.SouthEast => "southeast",
    WorldQuadrant.SouthWest => "southwest",
    _ => quadrant.ToString().ToLowerInvariant()
  };
}
