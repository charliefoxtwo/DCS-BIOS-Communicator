using System.Collections.Generic;

namespace DcsBios.Communicator.Configuration;

public interface IAircraftBiosConfiguration : IDictionary<string, BiosCategory>
{
    string AircraftName { get; }
    HashSet<string> Aliases { get; }
}
