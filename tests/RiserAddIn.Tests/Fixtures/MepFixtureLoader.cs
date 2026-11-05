using System.Text.Json;
using RiserAddIn.Core.Application.DTOs;
using RiserAddIn.Core.Domain.Models;

namespace RiserAddIn.Tests.Fixtures;

/// <summary>
///     Loads serialized MEP topology fixtures from disk for Revit-free unit testing.
/// </summary>
public static class MepFixtureLoader
{
    /// <summary>
    ///     Loads the raw MEP dump from a JSON file in the test output `Fixtures` directory.
    /// </summary>
    public static RawMepSystemDump LoadRawDump(string fileName = "mep_system_sample.json")
    {
        var baseDir = AppContext.BaseDirectory;
        var fixturePath = Path.Combine(baseDir, "Fixtures", fileName);

        if (!File.Exists(fixturePath))
        {
            throw new FileNotFoundException($"MEP JSON fixture was not found at '{fixturePath}'.", fixturePath);
        }

        var jsonContent = File.ReadAllText(fixturePath);
        var dump = JsonSerializer.Deserialize<RawMepSystemDump>(jsonContent);

        return dump ?? throw new InvalidOperationException($"Failed to deserialize fixture '{fileName}'.");
    }

    /// <summary>
    ///     Loads the sample fixture and maps it directly into a domain <see cref="MepGraph" />.
    /// </summary>
    public static MepGraph LoadSampleGraph(string fileName = "mep_system_sample.json")
    {
        return LoadRawDump(fileName).ToDomainGraph();
    }
}
