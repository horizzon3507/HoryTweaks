"""Check saved IDs, network order, task types and translations against the original mod."""
import json
import re
import subprocess
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
# Options added after the baseline. Appending here keeps every saved ID and its order under test.
ADDED = {
    "60136": ("SlashNameCmd", "String", "slashNameCmd", "accessLevels, 4", "ModerationSettings", [], []),
    "60409": ("ReviewRoleClaims", "Boolean", "reviewRoleClaims", "true", "SystemSettings", [], []),
}
REMOVED = {"60397"}


def baseline(path):
    return subprocess.check_output(["git", "show", f"e8320628:{path}"], cwd=ROOT, text=True)


def ordered_ids(source):
    # Expand the explicit task tuples before comparing registration order.
    source = re.sub(r"\((23\d{3}), \w+\)", r"Task(\1)", source)
    calls = r"(\w+Item\.Create|new PresetOptionItem|\.(?:Heading|Toggle|Number|Choice|Duration)|RegisterSabotages|Group|Task)\((?:\d, )?(\d+)[,)]"
    for method, raw_id in re.findall(calls, source):
        first = int(raw_id)
        count = 8 if method == "RegisterSabotages" else 1
        yield from range(first, first + count)


def check_definitions(old, new):
    sections = dict(re.findall(r'Section (\w+) = new\(TabGroup\.(\w+),', new))
    kinds = dict(Heading="Text", Toggle="Boolean", Number="Integer", Choice="String", Duration="Float")
    old_rows = re.findall(
        r'(\w+) = (\w+)OptionItem.Create\((\d+), Translator.Get\("(\w+)"\), '
        r'(.*?)TabGroup\.(\w+)(?:, false)?\)([^;]*);', old)
    expected = {}
    for field, kind, number, key, values, tab, style in old_rows:
        parent = re.findall(r'\.SetParent\((\w+)\)', style)
        fmt = re.findall(r'\.SetValueFormat\(OptionFormat\.(\w+)\)', style)
        expected[number] = (field, kind, key, values.removesuffix(", "), tab, parent, fmt)
    rows = re.findall(r'OptionItem (\w+) = (\w+)\.(\w+)\((\d+), "(\w+)"(.*?)\)(?:\.Set\w+\([^;]+)?;', new)
    assert len(rows) == 147 + len(ADDED) - len(REMOVED), f"Missing option declarations: {len(rows)}"
    assert not ADDED.keys() & expected.keys(), "New option reuses a saved ID"
    assert REMOVED <= expected.keys(), "Removed option was not in the baseline"
    assert not REMOVED & {row[3] for row in rows}, "Removed option is still declared"
    expected.update(ADDED)
    for field, section, method, number, key, args in rows:
        parent = re.findall(r', parent: (\w+)', args)
        fmt = re.findall(r', OptionFormat\.(\w+)', args)
        values = args.split(", parent:")[0].split(", OptionFormat.")[0].removeprefix(", ")
        if method == "Toggle" and not values:
            values = "false"
        if method == "Duration":
            fmt = ["Seconds"]
        actual = (field, kinds[method], key, values, sections[section], parent, fmt)
        assert actual == expected[number], (number, expected[number], actual)


def original_tasks(source):
    types = {field: name for name, field in re.findall(
        r"TaskTypes\.(\w+)\] = Options.(\w+)", baseline("Patches/TaskAssignPatch.cs")
    )}
    rows = (r'(\w+) = BooleanOptionItem.Create\((23\d{3}), Translator.Get\("(\w+)"\), '
            r'false, TabGroup.ModSettings, false\).*?\.SetParent\((\w+)\);')
    group = None
    for field, number, key, parent in re.findall(rows, source, re.S):
        if parent == "OverrideTaskSettings":
            group = field
            yield "Group", number, None, key
        else:
            assert parent == group, f"Unexpected task group for {field}"
            yield "Task", number, types[field], key


old = baseline("Modules/CustomOptionsHolder.cs")
new = (ROOT / "Modules/CustomOptionsHolder.cs").read_text()
ids = [number for number in ordered_ids(new) if str(number) not in ADDED]
check_definitions(old, new)
assert ids == [number for number in ordered_ids(old) if str(number) not in REMOVED], "Option IDs or wire order changed"
assert not {60980, 60981}.intersection(ids), "Retired Sheriff IDs reused"
assert len(ids) == len(set(ids)) == 253 - len(REMOVED), "Missing or duplicate option IDs"

aliases = dict(re.findall(r'(\w+) => "(disable\w+)"', new))
tasks = []
for number, key, body in re.findall(r'Group\((23\d{3}), "(\w+)",(.*?)\);', new, re.S):
    tasks.append(("Group", number, None, key))
    for task_id, name in re.findall(r'\((23\d{3}), (\w+)\)', body):
        tasks.append(("Task", task_id, name, aliases.get(name, "disable" + name)))
assert tasks == list(original_tasks(old)), "Task mapping changed"
assert len(tasks) == 81 and len({row[2] for row in tasks if row[2]}) == 73
languages = list((ROOT / "Resources/Language").glob("*.json"))
assert len(languages) == 6
commands = re.findall(r'new\("(/\w+)", "(\w+)"', (ROOT / "Modules/ChatCommand.cs").read_text())
assert len(commands) == len(dict(commands)) == 54
original = re.findall(r'Name = new\[\] { "(/\w+)" }.*?Translator.Get\("(\w+)"', baseline("Modules/CommandHelper.cs"))
assert len(original) == 44
assert set(original) <= set(commands), set(original) - set(commands)
client = (ROOT / "Patches/ClientOptionsPatch.cs").read_text()
bindings = re.findall(r'new\("(\w+)", Main\.(\w+)', client)
assert len(bindings) == len(dict(bindings)) == 15
assert ("essentialBadge", "EssentialBadge") in bindings
expected = json.loads((ROOT / "Resources/Language/English.json").read_text())
assert all(key in expected for key, field in bindings)
for language in languages:
    pairs = json.loads(language.read_text(), object_pairs_hook=list)
    labels = dict(pairs)
    assert len(pairs) == len(labels), f"{language.name} has duplicate keys"
    assert all(labels.get(key) for key in expected), f"{language.name} missing or empty labels"
    for _, key in commands:
        assert labels.get(key), f"{language.name} missing {key}"
    for _, _, _, key in tasks:
        assert labels.get(key), f"{language.name} missing {key}"
print(f"Verified {len(ids) + len(ADDED)} IDs, {len(tasks)} task settings, {len(commands)} commands and {len(languages)} languages")
