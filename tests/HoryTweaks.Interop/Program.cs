using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using System.Text;
using System.Text.Json;
if (args.Length is < 2 or > 3 || !File.Exists(args[0]) || !Directory.Exists(Path.Combine(args[1], "interop")))
{
    Console.Error.WriteLine("Usage: HoryTweaks.Interop <HT.dll> <BepInEx directory> [interop override]");
    return 2;
}
string interop = args.Length == 3 ? args[2] : Path.Combine(args[1], "interop");
if (!File.Exists(Path.Combine(interop, "Assembly-CSharp.dll")))
    throw new FileNotFoundException($"Missing game assembly in {interop}");
using var resolver = new DefaultAssemblyResolver();
resolver.AddSearchDirectory(interop);
resolver.AddSearchDirectory(Path.Combine(args[1], "core"));
resolver.AddSearchDirectory(Path.GetDirectoryName(typeof(object).Assembly.Location));
using var plugin = AssemblyDefinition.ReadAssembly(args[0], new ReaderParameters { AssemblyResolver = resolver });
var module = plugin.MainModule;
var bytes = File.ReadAllBytes(args[0]);
foreach (string name in new[] { "Sheriff", "SettingsSearch", "HT Search", "searchHT", "FixDarkThemeForSearchBar", "allCommandsFull", "/allmapvote", "extendedNames", "ExtendedName", "GetBroadcastVersion", "HiddenColors", "hiddenColorHost", "allowFortegreen", "noColor", "Fortegreen" })
    if (bytes.AsSpan().IndexOf(Encoding.UTF8.GetBytes(name)) >= 0 || bytes.AsSpan().IndexOf(Encoding.Unicode.GetBytes(name)) >= 0)
        throw new InvalidDataException($"Removed feature found in {args[0]}: {name}");
foreach (var name in new[] { "ChatHistory", "MatchSummary", "MatchResults", "UnlockEverything", "PlayerCard", "OutfitPresets", "FavoriteColor", "Changelog", "EACR", "RpcPayload", "RoleClaims", "PlayerNamePatches", "GhostLabels", "HostRoomKind", "HostFeatures", "EvilSelection", "EvilTweaksMenu", "EvilTweaks", "EvilRoles", "EvilKill", "RoleTrade", "FakeVisual", "MenuTheme", "MenuTint", "KeepEquippedCosmetics", "AnimationStudio", "AnimationExport" })
    if (module.GetType("HoryTweaks." + name) == null) throw new InvalidDataException($"Missing {name}");
if (!module.Resources.Any(r => r.Name == "HoryTweaks.Resources.Images.HoryTweaks-Mod.png")) throw new InvalidDataException("Missing mod stamp");
var languages = module.Resources.OfType<EmbeddedResource>().Where(r => r.Name.StartsWith("HoryTweaks.Resources.Language.")).ToArray();
if (languages.Length != 6) throw new InvalidDataException("Expected six embedded languages");
foreach (var language in languages)
{
    using var stream = language.GetResourceStream();
    using var labels = JsonDocument.Parse(stream);
    foreach (string key in new[] { "voteDesc", "helpDesc", "historyDesc", "summaryDesc", "playerDesc", "colorAllDesc", "nameDesc", "outfitPresets", "reviewRoleClaims", "roleClaimsNotice", "ventMode", "ventModeOn", "essentialBadge", "tweaksChat", "tweaksDisplay", "tweaksLobby", "tweaksHost", "tweaksMatch", "studioAudio", "studioClassic", "studioExport", "studioNoView", "hostFeatureGuest", "hostFeatureRecreate", "hostFeatureListing", "evilRoom", "evilRoomNext", "forceSkipButton", "evilStart", "evilStartLobby", "forceSkipNoMeeting", "back", "lightningKill", "lightningKillOn", "hundredTasks", "hundredTasksOn", "evilCtrlHint", "paintNeedsPlayers", "paintEveryone", "paintEveryoneOn", "paintOff", "studioName", "studioYou", "studioOther", "studioColor", "studioHat", "studioSkin", "studioVisor", "studioPet", "studioWorn", "studioKiller", "studioVictim", "studioNone", "studioRecord", "studioPhoto", "studioSaving", "studioSaved", "studioFailed", "studioFrames", "studioSheet", "studioStill", "chooseClass", "chooseClassOn", "chooseClassHint", "killMode", "killModeOn", "killNormal", "killViper", "killCleaner", "killNormalDesc", "killViperDesc", "killCleanerDesc", "killViperLater", "killViperRole", "fakeVisual", "fakeVisualOn", "powerOff", "evilNoEffect", "powerClassicOnly", "studioPlate", "studioSearch", "studioSwap", "studioRandom", "studioAnimation", "studioKillerTag", "studioVictimTag", "studioMine", "studioPlay", "studioRecordKill" })
        if (string.IsNullOrWhiteSpace(labels.RootElement.GetProperty(key).GetString()))
            throw new InvalidDataException($"Empty {key} in {language.Name}");
}
var changelogs = module.Resources.OfType<EmbeddedResource>().Where(r => r.Name.StartsWith("HoryTweaks.Resources.Changelog.")).ToArray();
if (changelogs.Length != 16) throw new InvalidDataException("Expected a changelog for each of the 16 game languages");
foreach (var changelog in changelogs)
{
    using var reader = new StreamReader(changelog.GetResourceStream());
    string described = reader.ReadLine()?.Split(' ')[0], built = plugin.Name.Version.ToString(3);
    if (described != built) throw new InvalidDataException($"{changelog.Name} describes {described}, but the plugin is {built}");
}
Console.WriteLine($"{args[0]} passed feature and language checks");
int checks = 0, failures = 0;
foreach (var member in module.GetMemberReferences().Concat<MemberReference>(module.GetTypeReferences()))
{
    var scope = (member is TypeReference type ? type : member.DeclaringType)?.Scope?.Name;
    if (scope == null || scope == "netstandard" || scope.StartsWith("System") || scope == module.Name) continue;
    checks++;
    try
    {
        if (member.Resolve() != null) continue;
        Console.WriteLine($"Unresolved {scope} {member}");
    }
    catch (Exception error) { Console.WriteLine($"{member}: {error.Message}"); }
    failures++;
}
Console.WriteLine($"{checks} game and plugin references, {failures} unresolved");

// Inspect attribute targets without loading the game or running plugin code.
int targets = 0;
foreach (var patch in module.GetTypes())
{
    var attributes = patch.CustomAttributes.Where(a => a.AttributeType.Name == "HarmonyPatch").ToArray();
    foreach (var hook in patch.Methods.Where(m => (m.Name is "Prefix" or "Postfix" && attributes.Length > 0) ||
        m.CustomAttributes.Any(a => a.AttributeType.Name is "HarmonyPrefix" or "HarmonyPostfix")))
    {
        // Harmony passes char arguments as one byte, which corrupts every non-Latin script.
        if (hook.Parameters.Any(p => p.ParameterType.GetElementType().FullName == "System.Char"))
            throw new InvalidDataException($"Hook takes a char: {hook}");
        var values = attributes.Concat(hook.CustomAttributes.Where(a => a.AttributeType.Name == "HarmonyPatch"))
            .SelectMany(a => a.ConstructorArguments).ToArray();
        var owner = values.Select(a => a.Value).OfType<TypeReference>().FirstOrDefault();
        string name = values.Select(a => a.Value).OfType<string>().FirstOrDefault();
        if (owner == null || name == null) throw new InvalidDataException($"Missing target for {hook}");
        foreach (var value in values.Where(v => v.Type.FullName == "HarmonyLib.MethodType"))
        {
            var kind = value.Type.Resolve().Fields.Single(f => f.HasConstant && Equals(f.Constant, value.Value));
            name = kind.Name switch { "Getter" => "get_" + name, "Setter" => "set_" + name, _ => name };
        }
        var signature = values.Select(v => v.Value).OfType<CustomAttributeArgument[]>().FirstOrDefault();
        var candidates = owner.Resolve().Methods.Where(m => m.Name == name && (signature == null ||
            m.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(
                signature.Select(v => ((TypeReference)v.Value).FullName)))).ToArray();
        targets++;
        if (candidates.Length == 1 && hook.Parameters.All(p => Matches(p, candidates[0]))) continue;
        Console.WriteLine($"{hook} => {owner.Name}.{name} ({candidates.Length} candidates)");
        foreach (var candidate in candidates)
            Console.WriteLine(string.Join(", ", candidate.Parameters.Select(p => $"{p.ParameterType} {p.Name}")));
        failures++;
    }
}
Console.WriteLine($"{targets} static Harmony targets, {failures} total failures");
return failures == 0 ? 0 : 1;

static bool Matches(ParameterDefinition parameter, MethodDefinition target)
{
    string name = parameter.Name;
    if (name is "__state" or "__originalMethod" or "__runOriginal" || name.StartsWith("___")) return true;
    var type = parameter.ParameterType.GetElementType();
    if (name == "__instance") return !target.IsStatic && type.FullName == target.DeclaringType.FullName;
    if (name == "__result") return type.FullName == target.ReturnType.GetElementType().FullName;
    var binding = parameter.CustomAttributes.FirstOrDefault(a => a.AttributeType.Name == "HarmonyArgument");
    var argument = binding?.ConstructorArguments.FirstOrDefault().Value;
    if (argument is string alias) name = alias;
    if (name.StartsWith("__") && int.TryParse(name[2..], out int position)) argument = position;
    var source = argument is int index ? target.Parameters.ElementAtOrDefault(index)
        : target.Parameters.FirstOrDefault(p => p.Name == name);
    return source?.ParameterType.GetElementType().FullName == type.FullName;
}
