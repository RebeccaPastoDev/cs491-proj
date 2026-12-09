import pathlib, shutil, sys, time
path = pathlib.Path(sys.argv[1]) / "arbiter_node.py"
text = path.read_text()
edits = [
    ('        self.declare_parameter("enable_physical_output", False)\n',
     '        self.declare_parameter("enable_physical_output", False)\n'
     '        self.declare_parameter("enable_physical_auto", False)\n'),
    ('        # Autonomous execution remains simulation-only.\n        if self.physical_mode:\n',
     '        # Physical autonomy needs explicit startup permission.\n'
     '        if self.physical_mode and not self.get_parameter(\n'
     '                "enable_physical_auto").value:\n'),
]
for old, new in edits:
    assert text.count(old) == 1, "Unexpected content, nothing changed"
    text = text.replace(old, new)
compile(text, path.name, "exec")
backup = path.with_name(path.name + ".backup_" + time.strftime("%Y%m%d_%H%M%S"))
shutil.copy2(path, backup)
path.write_text(text)
print("PATCHED. Backup:", backup.name)
