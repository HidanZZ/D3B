using AssetsTools.NET.Extra;
using D3B.Data.Items;
using D3B.Data.Jobs;
using D3B.Data.Maps;
using D3B.Data.Monsters;
using D3B.Data.World;
using D3B.Scripts.Unity;

namespace D3B.Scripts.Extract;

/// <summary>Reads the world: the client's world graph, and the tables of the atlas (positions, sub-areas and their resources and monsters, areas, zaaps).</summary>
/// <remarks>
/// <see cref="Check"/> then holds the graph and the atlas against the maps, so that a client changing what the fields
/// mean, such as which bits of a cell's <c>linkedZone</c> name its zone, fails the extraction (client.md).
/// </remarks>
internal static class WorldExtractor
{
    private static readonly string[] _tables = ["mapsinformation", "subareas", "areas", "waypoints"];

    public static IReadOnlyList<string> Inputs(ClientInstall client)
    {
        return [GraphPath(client), .. _tables.Select(table => UnityDataTable.PathOf(client, table))];
    }

    private static string GraphPath(ClientInstall client)
    {
        return Path.Combine(client.StreamingAssets, "aa", "StandaloneWindows64", "worldassets_assets_all.bundle");
    }

    public static WorldGraph ReadGraph(ClientInstall client)
    {
        var path = GraphPath(client);

        if (!File.Exists(path))
            throw new FileNotFoundException($"The client has no world graph: {path} does not exist.", path);

        using var bundle = new UnityBundle(path);

        foreach (var file in bundle.Files)
        {
            var metadata = file.file.Metadata;

            foreach (var info in metadata.GetAssetsOfType(AssetClassID.MonoBehaviour))
            {
                var tree = UnityTypeTree.From(metadata.TypeTreeTypes[info.TypeIdOrIndex], "PathFindingData");

                if (!WorldGraphReader.IsGraph(tree))
                    continue;

                try
                {
                    var graph = WorldGraphReader.Read(UnityBundle.ReadObject(file, info), tree);

                    Console.WriteLine($"World graph: {graph.Vertices.Length:N0} vertices, {graph.Edges.Length:N0} edges, {graph.Transitions.Length:N0} transitions, {graph.Criteria.Length:N0} criteria");

                    return graph;
                }
                catch (ArgumentException exception)
                {
                    throw new InvalidDataException($"The world graph does not fit what the extractor measured: {exception.Message}", exception);
                }
            }
        }

        throw new InvalidDataException($"{path} holds no world graph.");
    }

    public static WorldAtlas ReadAtlas(ClientInstall client, ItemCatalog items, JobCatalog jobs, MonsterCatalog monsters, IReadOnlySet<(int SubAreaId, int MonsterId)> monsterSubAreas)
    {
        try
        {
            var positions = UnityDataTable.Read(client, "mapsinformation")
                .Select(row => (row.Key, Position: new MapPosition(
                    row.Record.UInt32("id"),
                    row.Record.Int16("posX"),
                    row.Record.Int16("posY"),
                    row.Record.UInt16("subAreaId"),
                    row.Record.SByte("worldMap"),
                    row.Record.Int32("nameId"),
                    row.Record.UInt32("m_flags"))))
                .ToList();

            foreach (var (key, position) in positions)
            {
                if (key != position.MapId)
                    throw new InvalidDataException($"The maps' information keys map {position.MapId} as {key}.");
            }

            var (subAreas, harvestables, inhabitants) = ReadSubAreas(client, items, jobs, monsters, monsterSubAreas);
            var areas = UnityDataTable.Read(client, "areas").Select(row => new Area(
                row.Record.Int32("id"),
                row.Record.Int32("nameId"),
                row.Record.Int32("superAreaId")));
            var waypoints = UnityDataTable.Read(client, "waypoints").Select(row => new Waypoint(
                row.Record.Int32("id"),
                row.Record.Int32("mapId"),
                row.Record.Int32("subAreaId"),
                row.Record.Boolean("activated")));
            var atlas = new WorldAtlas(
                positions.Select(row => row.Position).OrderBy(position => position.MapId).ToArray(),
                subAreas,
                areas.OrderBy(area => area.Id).ToArray(),
                waypoints.OrderBy(waypoint => waypoint.Id).ToArray(),
                harvestables,
                inhabitants);

            Console.WriteLine($"Atlas: {atlas.Positions.Length:N0} map positions, {atlas.SubAreas.Length:N0} sub-areas, {atlas.Areas.Length:N0} areas, {atlas.Waypoints.Length:N0} zaaps");

            return atlas;
        }
        catch (Exception exception) when (exception is ArgumentException or OverflowException)
        {
            throw new InvalidDataException($"The world's tables do not fit what the extractor measured: {exception.Message}", exception);
        }
    }

    /// <summary>Gets the monsters of each sub-area from the atlas, by sub-area and by monster, for the pages that ask where a monster lives (D624).</summary>
    /// <remarks>The sub-areas' own lists, as a hunt reads them: the monsters of events and quests only their own <c>subareas</c> name stay out.</remarks>
    public static SubAreaMonsters ReadSubAreaMonsters(WorldAtlas atlas, IReadOnlySet<(int SubAreaId, int MonsterId)> monsterSubAreas)
    {
        var lists = new Dictionary<int, IReadOnlyList<int>>();

        foreach (var subArea in atlas.SubAreas.Span)
        {
            if (subArea.MonsterCount > 0)
                lists[subArea.Id] = atlas.MonstersOf(subArea).ToArray();
        }

        var table = new SubAreaMonsters(lists);
        var monsters = lists.Values.SelectMany(list => list).Distinct().Count();

        Console.WriteLine($"Sub-area monsters: {lists.Count:N0} sub-areas, {monsters:N0} monsters, {lists.Values.Sum(list => list.Count):N0} pairs; pairs only the monsters name, left out: {monsterSubAreas.Count(pair => !lists.TryGetValue(pair.SubAreaId, out var list) || !list.Contains(pair.MonsterId)):N0}");

        return table;
    }

    /// <summary>Reads the sub-areas, in ascending order, each with the resources professions gather there and the monsters that live there.</summary>
    /// <remarks>
    /// <para>
    /// A sub-area's <c>harvestables</c> lists items: those a profession's skill gathers, and what harvesting may bring
    /// besides, such as loot boxes, which are no resource to look for there and are left out.
    /// </para>
    /// <para>
    /// A sub-area's <c>monsters</c> are kept whole. A monster's own <c>subareas</c> name every such pair in client
    /// 3.7.12.12, and 266 more, of 36 monsters of events and quests, such as Pwâk eggs and leprechauns, whom no sub-area
    /// lists: they are counted and left out, so that a hunt does not choose a sub-area for a monster an event brings.
    /// </para>
    /// </remarks>
    private static (SubArea[] SubAreas, int[] Harvestables, int[] Monsters) ReadSubAreas(ClientInstall client, ItemCatalog items, JobCatalog jobs, MonsterCatalog monsters, IReadOnlySet<(int SubAreaId, int MonsterId)> monsterSubAreas)
    {
        var resources = new HashSet<int>();

        foreach (var skill in jobs.Skills.Span)
        {
            if (skill.JobId is not Job.Base && skill.GatheredItemId is not Skill.NoItem)
                resources.Add(skill.GatheredItemId);
        }

        var records = UnityDataTable.ReadById(client, "subareas").OrderBy(record => record.Int32("id")).ToList();
        var subAreas = new SubArea[records.Count];
        var harvestables = new List<int>();
        var inhabitants = new List<int>();
        var pairs = new HashSet<(int SubAreaId, int MonsterId)>();
        var listed = 0;

        for (var i = 0; i < records.Count; i++)
        {
            var record = records[i];
            var id = record.Int32("id");
            var harvestable = record.Int32Array("harvestables");

            foreach (var item in harvestable)
            {
                if (!items.TryGetItem(item, out _))
                    throw new InvalidDataException($"Sub-area {id} lists harvestable {item}, which is no item of the client.");
            }

            var kept = harvestable.Where(resources.Contains).Distinct().Order().ToArray();
            var living = record.Int32Array("monsters").Distinct().Order().ToArray();

            foreach (var monster in living)
            {
                if (!monsters.TryGetMonster(monster, out _))
                    throw new InvalidDataException($"Sub-area {id} lists monster {monster}, which is no monster of the client.");

                pairs.Add((id, monster));
            }

            listed += harvestable.Length;
            subAreas[i] = new SubArea(
                id,
                record.Int32("nameId"),
                record.Int32("areaId"),
                checked((int)record.UInt32("level")),
                ZaapOf(id, record.Int32("associatedZaapMapId")),
                record.Boolean("basicAccountAllowed"),
                harvestables.Count,
                kept.Length,
                inhabitants.Count,
                living.Length);
            harvestables.AddRange(kept);
            inhabitants.AddRange(living);
        }

        var unlisted = monsterSubAreas.Where(pair => !pairs.Contains(pair)).ToList();

        Console.WriteLine($"Harvestables: {listed:N0} listed, {harvestables.Count:N0} of them resources of a profession");
        Console.WriteLine($"Inhabitants: {pairs.Count:N0} pairs, {subAreas.Count(subArea => subArea.MonsterCount > 0):N0} sub-areas, {inhabitants.Distinct().Count():N0} monsters; a monster's own sub-areas add {unlisted.Count:N0} pairs of {unlisted.Select(pair => pair.MonsterId).Distinct().Count():N0} monsters, left out, and lack {pairs.Count(pair => !monsterSubAreas.Contains(pair)):N0}");

        return (subAreas, [.. harvestables], [.. inhabitants]);
    }

    private static long ZaapOf(int subAreaId, int mapId)
    {
        // Every sub-area without a zaap of client 3.7.12.12 names map 0; any other value that is no map is not measured.
        return mapId switch
        {
            > 0 => mapId,
            0 => SubArea.NoZaap,
            _ => throw new InvalidDataException($"Sub-area {subAreaId} names zaap map {mapId}."),
        };
    }

    /// <summary>Gives the graph the maps' zones and elements where the client ships maps its graph was not made from again.</summary>
    /// <remarks>
    /// Client 3.8.3.7 changed the cells or elements of maps without remaking its world graph (client.md, "Client 3.8.3.7"):
    /// cells no path reaches made unwalkable, the zone left numbered 1, and doors given new ids. A vertex whose zone no
    /// walkable cell holds any more takes the map's one zone left when it was the map's only vertex, else is dropped with
    /// its edges; an interactive transition whose element the map no longer holds is dropped, since no bot can use it.
    /// A map the maps lack is left to <see cref="Check"/>, which fails on it. Client 3.8.4.8 remade its graph: nothing is
    /// reconciled there, and the client's graph is kept as it is (D656).
    /// </remarks>
    public static WorldGraph Reconcile(WorldGraph graph, IReadOnlyList<MapData> maps)
    {
        var byId = maps.ToDictionary(map => map.Id);
        var vertices = graph.Vertices.Span;
        var kept = new List<WorldVertex>(vertices.Length);
        var indices = new int[vertices.Length];
        var renumbered = 0;

        for (var i = 0; i < vertices.Length; i++)
        {
            var vertex = vertices[i];

            if (!byId.TryGetValue(vertex.MapId, out var map) || ZoneIsOn(map, vertex.Zone))
            {
                indices[i] = kept.Count;
                kept.Add(vertex);
                continue;
            }

            var alone = (i == 0 || vertices[i - 1].MapId != vertex.MapId) && (i == vertices.Length - 1 || vertices[i + 1].MapId != vertex.MapId);
            var zones = WalkableZones(map);

            if (alone && zones.Count == 1)
            {
                indices[i] = kept.Count;
                kept.Add(new WorldVertex(vertex.MapId, zones.Single()));
                renumbered++;
            }
            else
            {
                indices[i] = -1;
            }
        }

        var edges = new List<WorldEdge>(graph.Edges.Length);
        var transitions = new List<WorldTransition>(graph.Transitions.Length);
        var doors = 0;

        foreach (var edge in graph.Edges.Span)
        {
            var (from, to) = (indices[edge.From], indices[edge.To]);

            if (from < 0 || to < 0)
                continue;

            var first = transitions.Count;

            foreach (var transition in graph.TransitionsOf(edge))
            {
                if (transition.Type is WorldTransitionType.Interactive && byId.TryGetValue(vertices[edge.From].MapId, out var source) && !source.TryGetInteractive(transition.ElementId, out _))
                    doors++;
                else
                    transitions.Add(transition);
            }

            if (transitions.Count > first)
                edges.Add(new WorldEdge(from, to, first, transitions.Count - first));
        }

        Console.WriteLine($"World graph against the maps: {renumbered:N0} vertices given their map's one zone left, {vertices.Length - kept.Count:N0} dropped with a zone no walkable cell holds; {doors:N0} interactive transitions dropped with an element their map no longer holds, {graph.Edges.Length - edges.Count:N0} edges with them");

        return renumbered == 0 && kept.Count == vertices.Length && doors == 0
            ? graph
            : new WorldGraph(kept.ToArray(), edges.ToArray(), transitions.ToArray(), graph.Criteria);
    }

    private static HashSet<int> WalkableZones(MapData map)
    {
        var zones = new HashSet<int>();

        foreach (var cell in map.Cells.Span)
        {
            if (cell.Properties.HasFlag(MapCellProperties.Walkable))
                zones.Add(cell.Zone);
        }

        return zones;
    }

    /// <summary>Holds the graph and the atlas against the maps, failing on what contradicts what the extractor measured.</summary>
    public static void Check(WorldGraph graph, WorldAtlas atlas, IReadOnlyList<MapData> maps)
    {
        var byId = maps.ToDictionary(map => map.Id);

        foreach (var vertex in graph.Vertices.Span)
        {
            if (!byId.TryGetValue(vertex.MapId, out var map))
                throw new InvalidDataException($"The world graph names map {vertex.MapId}, which the client does not hold.");

            if (!ZoneIsOn(map, vertex.Zone))
                throw new InvalidDataException($"The world graph names zone {vertex.Zone} of map {vertex.MapId}, which no walkable cell has: a cell's zone may no longer be the high bits of its linkedZone.");
        }

        var interactives = 0;
        var elsewhere = 0;

        foreach (var edge in graph.Edges.Span)
        {
            var source = byId[graph.Vertices.Span[edge.From].MapId];

            foreach (var transition in graph.TransitionsOf(edge))
            {
                if (transition.Type is not WorldTransitionType.Interactive)
                    continue;

                if (!source.TryGetInteractive(transition.ElementId, out var element))
                    throw new InvalidDataException($"A transition of map {source.Id} uses element {transition.ElementId}, which the map does not hold.");

                interactives++;

                if (element.CellId != transition.CellId)
                    elsewhere++;
            }
        }

        foreach (var position in atlas.Positions.Span)
        {
            if (!byId.ContainsKey(position.MapId))
                throw new InvalidDataException($"The maps' information names map {position.MapId}, which the client does not hold.");
        }

        var offGraph = 0;

        foreach (var waypoint in atlas.Waypoints.Span)
        {
            if (!byId.ContainsKey(waypoint.MapId))
                throw new InvalidDataException($"Zaap {waypoint.Id} stands on map {waypoint.MapId}, which the client does not hold.");

            // Client 3.7.13.17 placed a zaap in a zone its graph does not reach yet; a path never teleports to a zaap
            // without a vertex, so it is kept as the client lists it.
            if (!graph.Contains(waypoint.MapId))
                offGraph++;
        }

        Console.WriteLine($"Checked: every vertex's zone is on its map; {interactives:N0} interactive transitions use an element of their map, {elsewhere:N0} from another cell than the element's; zaaps on a map the world graph lacks, which no path teleports to: {offGraph:N0}");
    }

    private static bool ZoneIsOn(MapData map, int zone)
    {
        foreach (var cell in map.Cells.Span)
        {
            if (cell.Properties.HasFlag(MapCellProperties.Walkable) && cell.Zone == zone)
                return true;
        }

        return false;
    }
}
