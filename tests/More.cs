using EnvDesk;
static class More
{
    public static void Test(string tmp, Action<string, Action> check)
    {
        check("skip invalid shell names and multiline environment on export", () =>
        {
            var rows = new[]{new Row("ProgramFiles(x86)","x",Origin.Inherited),new Row("MULTI","x\ny",Origin.Inherited),
                new Row("GOOD","1",Origin.Managed),new Row("USER_KEY","secret",Origin.Managed),new Row("DERIVED","$HOME",Origin.Profile,true),new Row("GONE","",Origin.Removed)};
            var result = Exchange.Select(rows, true, false);
            if (result.Count != 1 || result[0].Key != "GOOD") throw new Exception("incorrect selection");
        });
        check("malformed assignment is never treated as a literal", () =>
        {
            string file = Path.Combine(tmp, "malformed");
            File.WriteAllText(file, "export VAR='a' && echo 'b'\n");
            var db = new Workspace(new(Shell.Zsh, file), new(), tmp);
            if (!db.Rows["VAR"].Expression) throw new Exception("expression");
        });
        check("same profile links and malformed encodings", () =>
        {
            string file = Path.Combine(tmp, "real"), link = Path.Combine(tmp, "shortcut");
            File.WriteAllText(file, "# hello\n");
            File.CreateSymbolicLink(link, file);
            var db = new Workspace(new(Shell.Zsh, link), new(), tmp);
            db.Put("HELLO", "world");
            if (new FileInfo(link).LinkTarget != file || !File.ReadAllText(file).Contains("world")) throw new Exception("link broken");
            File.WriteAllBytes(file, [0xff, 0xfe, 0, 0]);
            try { new Workspace(new(Shell.Zsh, link), new(), tmp); throw new Exception("expected rejection"); } catch (System.Text.DecoderFallbackException) { }
        });
        check("windows PowerShell UTF8 BOM on existing ascii file", () =>
        {
            string file = Path.Combine(tmp, "windows.ps1");
            File.WriteAllText(file, "# hi\r\n");
            var db = new Workspace(new(Shell.WindowsPowerShell, file), new(), tmp);
            db.Put("DATA", "中文");
            if (!File.ReadAllBytes(file).AsSpan().StartsWith(System.Text.Encoding.UTF8.Preamble)) throw new Exception("missing BOM");
        });
        check("reopened shell assignments correctly preserve single quotes and backslashes", () =>
        {
            foreach (var shell in new[] { Shell.Bash, Shell.Fish, Shell.PowerShell })
            {
                var target = new Target(shell, Path.Combine(tmp, "literals-" + shell));
                var db = new Workspace(target, new(), tmp);
                foreach (var v in new[] { "", "'", "'\\''", "\\\\'", "a‘’‛b", "C:\\", "' #", "‘; echo BAD; ‘" })
                {
                    db.Import(new() { { "V", v } });
                    if (new Workspace(target, new(), tmp).Rows["V"].Value != v) throw new Exception("quote failure");
                }
            }
        });
        check("missing final newline never joins the managed region", () =>
        {
            string file = Path.Combine(tmp, "nonl");
            File.WriteAllText(file, "# manual");
            var db = new Workspace(new(Shell.Zsh, file), new(), tmp);
            db.Put("TEST", "1");
            if (!File.ReadAllText(file).StartsWith("# manual\n# >>>")) throw new Exception("start marker");
        });
        check("skip trailing shell continuation", () =>
        {
            string file = Path.Combine(tmp, "continuation");
            File.WriteAllText(file, "echo foo \\");
            try { new Workspace(new(Shell.Zsh, file), new(), tmp).Put("TEST", "1"); } catch (InvalidDataException) { return; }
            throw new Exception("unsafe continuation");
        });
    }
}
