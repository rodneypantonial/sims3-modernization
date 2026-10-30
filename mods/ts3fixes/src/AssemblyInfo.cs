using System.Reflection;
using Sims3.SimIFace;

// TuningControl.TuneAssemblies skips any assembly without this attribute, and tuning is what runs Instantiator's
// static constructor (which applies the fixes).
[assembly: Tunable]
// The game saves [PersistableStatic] fields only of assemblies with this attribute: PlayedStore.sPlayedHouseholds (docs/14 §8.6).
[assembly: PersistableStatic]
[assembly: AssemblyTitle("Ts3Fixes")]
[assembly: AssemblyVersion("0.1.0.0")]
