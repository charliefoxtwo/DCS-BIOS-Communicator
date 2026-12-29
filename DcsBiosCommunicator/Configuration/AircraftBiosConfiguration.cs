using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Aliases = System.Collections.Generic.Dictionary<
    string,
    System.Collections.Generic.HashSet<string>
>;

namespace DcsBios.Communicator.Configuration;

/// <summary>
/// A nested dictionary class containing all bios commands and their properties for a specific aircraft
/// </summary>
public class AircraftBiosConfiguration
    : Dictionary<string, BiosCategory>,
        IAircraftBiosConfiguration
{
    public string AircraftName { get; private set; } = null!;

    public HashSet<string> Aliases { get; private set; } = null!;

    /// <summary>
    /// Parses all json files within the provided directories into <see cref="AircraftBiosConfiguration"/>s (basically
    /// just nested dictionaries).
    /// </summary>
    /// <remarks>
    /// This assumes that the directory contains a single aliases file <paramref name="aliasesFileName"/>. Skips all unparseable files and logs accordingly.
    /// </remarks>
    /// <param name="aliasesFileName">Name of the file containing the aliases, e.g. <code>AircraftAliases.json</code></param>
    /// <param name="logger">Logger</param>
    /// <param name="configLocations">Directories containing json configuration files outlining all available DCS-BIOS inputs/outputs</param>
    /// <returns>Parsed aircraft configurations</returns>
    public static async Task<AircraftBiosConfiguration[]> AllConfigurations(
        string? aliasesFileName = null,
        ILogger<AircraftBiosConfiguration>? logger = null,
        params string[] configLocations
    )
    {
        if (configLocations.Length == 0)
        {
            logger?.LogWarning("No configuration locations were provided.");
            return [];
        }

        var allFiles = new List<FileInfo>();
        foreach (var location in configLocations)
        {
            var resolvedDirectory = ResolveDirectoryPath(location);
            if (!Directory.Exists(resolvedDirectory))
            {
                logger?.LogWarning(
                    "No config files found because directory {ConfigDirectory} does not exist.",
                    resolvedDirectory
                );
                continue;
            }

            var directoryFiles = new DirectoryInfo(resolvedDirectory)
                .EnumerateFiles("*.json", SearchOption.AllDirectories)
                .ToList();

            if (directoryFiles.All(f => f.Name == aliasesFileName))
            {
                logger?.LogWarning(
                    "No config files found in directory {ConfigDirectory}.",
                    resolvedDirectory
                );
            }

            allFiles.AddRange(directoryFiles);
        }

        var aliasTasks = allFiles
            .Where(f => f.Name == aliasesFileName)
            .Select(f => GetAliases(f, logger));
        var aliasResults = await Task.WhenAll(aliasTasks);

        var aliases = new Aliases();

        foreach (var result in aliasResults)
        {
            foreach (var (key, value) in result)
            {
                aliases.Add(key, value);
            }
        }

        var configTasks = allFiles
            .Where(f => f.Name != aliasesFileName)
            .Select(f => BuildFromConfiguration(f, aliases, logger));

        return [.. (await Task.WhenAll(configTasks)).Where(c => c != null).Select(c => c!)];
    }

    /// <summary>
    /// Creates a configuration from a single json file
    /// </summary>
    /// <param name="configFile">File to create a configuration from</param>
    /// <param name="allAliases">Potential naming aliases to consider: BIOS module -> [DCS code alias]</param>
    /// <param name="logger">Logger</param>
    /// <returns></returns>
    public static async Task<AircraftBiosConfiguration?> BuildFromConfiguration(
        FileSystemInfo configFile,
        Aliases? allAliases = null,
        ILogger<AircraftBiosConfiguration>? logger = null
    )
    {
        var fileData = await File.ReadAllTextAsync(configFile.FullName);

        try
        {
            // polymorphic discriminator properties are not guaranteed to come first
            var serializationOptions = new JsonSerializerOptions
            {
                AllowOutOfOrderMetadataProperties = true,
            };

            var dcsConfiguration = JsonSerializer.Deserialize<AircraftBiosConfiguration>(
                fileData,
                new ConfigurationSerializerContext(serializationOptions).AircraftBiosConfiguration
            );

            if (dcsConfiguration is null)
            {
                throw new JsonException();
            }

            dcsConfiguration.AircraftName = Path.GetFileNameWithoutExtension(configFile.FullName);
            dcsConfiguration.Aliases =
                allAliases != null
                && allAliases.TryGetValue(dcsConfiguration.AircraftName, out var aircraftAliases)
                    ? aircraftAliases
                    : [];

            return dcsConfiguration;
        }
        catch (JsonException ex)
        {
            logger?.LogWarning(
                "Error parsing config file {ConfigFile}, skipping...",
                configFile.FullName
            );
            logger?.LogDebug(ex, "exception:");
            return null;
        }
    }

    /// <summary>
    /// Returns all supported aliases.
    /// </summary>
    /// <param name="aliasFile">File where aliases are saved</param>
    /// <param name="logger"></param>
    /// <returns>BIOS module -> [DCS code]</returns>
    private static async Task<Aliases> GetAliases(
        FileSystemInfo aliasFile,
        ILogger<AircraftBiosConfiguration>? logger = null
    )
    {
        var fileData = await File.ReadAllTextAsync(aliasFile.FullName);
        try
        {
            var dict =
                JsonSerializer.Deserialize<Aliases>(
                    fileData,
                    ConfigurationSerializerContext.Default.Aliases
                ) ?? new Aliases();

            var r = dict.SelectMany(kvp => kvp.Value.Select(module => (module, kvp.Key)))
                .GroupBy(t => t.module)
                .ToDictionary(g => g.Key, g2 => g2.Select(t => t.Key).ToHashSet());
            return r;
        }
        catch (JsonException ex)
        {
            logger?.LogWarning(
                "Error parsing alias file {AliasFile}, skipping...",
                aliasFile.FullName
            );
            logger?.LogDebug(ex, "exception:");
            return new Aliases();
        }
    }

    private static string ResolveDirectoryPath(string directory)
    {
        return FullOrRelativePath(Environment.ExpandEnvironmentVariables(directory));
    }

    private static string FullOrRelativePath(string path)
    {
        return Path.IsPathFullyQualified(path)
            ? path
            : Path.Combine(Environment.CurrentDirectory, path);
    }
}

[JsonSerializable(typeof(AircraftBiosConfiguration))]
[JsonSerializable(typeof(Aliases), TypeInfoPropertyName = nameof(Aliases))]
internal partial class ConfigurationSerializerContext : JsonSerializerContext;
