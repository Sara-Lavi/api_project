"""Tests for protect_tests.py.

Run with: python .claude/hooks/test_protect_tests.py -v
(`python -m unittest <path>` does not work here, because the folder name .claude starts with a dot.)

Each test feeds a PreToolUse JSON payload to the hook in a subprocess. The tests use a temporary git
repository (CLAUDE_PROJECT_DIR) and a temporary home folder, so the real repository is not touched.
"""
import json
import os
import shutil
import stat
import subprocess
import sys
import tempfile
import unittest
from contextlib import contextmanager

HOOK = os.path.join(os.path.dirname(os.path.abspath(__file__)), "protect_tests.py")
TEST_FILE = "ApiProject.Tests/UnitTests/Services/UserServiceTests.cs"
NEW_TEST = "ApiProject.Tests/NewTests.cs"


def _force_remove(func, path, _exc):
    os.chmod(path, stat.S_IWRITE)
    func(path)


class HookTestCase(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.tmp = tempfile.mkdtemp(prefix="protect_tests_")
        cls.repo = os.path.join(cls.tmp, "repo")
        cls.home = os.path.join(cls.tmp, "home")
        os.makedirs(os.path.join(cls.home, ".claude"))
        os.makedirs(cls.repo)
        cls.env = dict(os.environ, CLAUDE_PROJECT_DIR=cls.repo, HOME=cls.home, USERPROFILE=cls.home,
                       GIT_AUTHOR_NAME="Test", GIT_AUTHOR_EMAIL="test@example.com",
                       GIT_COMMITTER_NAME="Test", GIT_COMMITTER_EMAIL="test@example.com",
                       GIT_CONFIG_NOSYSTEM="1")
        files = {
            "ApiProject.Tests/ApiProject.Tests.csproj": '<Project Sdk="Microsoft.NET.Sdk"></Project>\n',
            TEST_FILE: "public class UserServiceTests { }\n",
            "ApiProject/ApiProject.csproj": '<Project Sdk="Microsoft.NET.Sdk.Web"></Project>\n',
            "ApiProject/Program.cs": "// program\n",
            "README.md": "readme\n",
            ".claude/settings.json": "{}\n",
            ".claude/hooks/protect_tests.py": "# copy\n",
            "s_clean.py": "print('hello')\n",
            "s_tests.py": "open('ApiProject.Tests/x.cs', 'w')\n",
            "s_build.py": "open('ApiProject/ApiProject.csproj', 'a')\n",
            "x.props": "<Project></Project>\n",
        }
        for rel, text in files.items():
            cls.write(rel, text)
        cls.git("init", "-q", "-b", "main")
        cls.git("add", "-A")
        cls.git("commit", "-q", "-m", "base")
        cls.git("checkout", "-q", "-b", "tests-change")
        cls.write(TEST_FILE, "public class UserServiceTests { /* changed */ }\n")
        cls.git("commit", "-q", "-am", "change a test")
        cls.git("checkout", "-q", "main")
        cls.git("checkout", "-q", "-b", "other-change")
        cls.write("README.md", "readme, changed\n")
        cls.git("commit", "-q", "-am", "change the readme")
        cls.git("checkout", "-q", "main")
        cls.write("tests.patch", cls.git("diff", "main", "tests-change"))
        cls.write("other.patch", cls.git("diff", "main", "other-change"))
        cls.write(TEST_FILE, "public class UserServiceTests { /* stashed */ }\n")
        cls.git("stash", "push", "-q", "-m", "test change")
        cls.write(NEW_TEST, "public class NewTests { }\n")

    @classmethod
    def tearDownClass(cls):
        shutil.rmtree(cls.tmp, onexc=_force_remove)

    @classmethod
    def write(cls, rel, text):
        path = os.path.join(cls.repo, rel)
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, "w", encoding="utf-8", newline="\n") as f:
            f.write(text)

    @classmethod
    def git(cls, *args):
        r = subprocess.run(["git", *args], cwd=cls.repo, env=cls.env, capture_output=True, text=True, check=True)
        return r.stdout

    def path(self, rel):
        return os.path.join(self.repo, rel)

    def run_raw(self, raw):
        r = subprocess.run([sys.executable, HOOK], input=raw.encode("utf-8"), env=self.env,
                           capture_output=True, timeout=120)
        self.assertEqual(r.returncode, 0, r.stderr.decode("utf-8", "replace"))
        out = r.stdout.decode("utf-8", "replace").strip()
        if not out:
            return "allow"
        return json.loads(out)["hookSpecificOutput"]["permissionDecision"]

    def decision(self, tool, tool_input, cwd=None):
        return self.run_raw(json.dumps({"hook_event_name": "PreToolUse", "tool_name": tool,
                                        "tool_input": tool_input, "cwd": cwd or self.repo}))

    def check_file(self, expected, tool, tool_input):
        with self.subTest(tool=tool, input=tool_input):
            self.assertEqual(self.decision(tool, tool_input), expected)

    def check_cmd(self, expected, *commands, tool="Bash"):
        for command in commands:
            with self.subTest(tool=tool, command=command):
                self.assertEqual(self.decision(tool, {"command": command}), expected)

    @contextmanager
    def local_change(self):
        path = self.path(TEST_FILE)
        with open(path, "rb") as f:
            original = f.read()
        with open(path, "ab") as f:
            f.write(b"// local change\n")
        try:
            yield
        finally:
            with open(path, "wb") as f:
                f.write(original)


class EditWriteTests(HookTestCase):
    def test_tracked_test_file_is_locked(self):
        self.check_file("deny", "Edit", {"file_path": self.path(TEST_FILE), "old_string": "a", "new_string": "b"})
        self.check_file("deny", "Write", {"file_path": self.path(TEST_FILE), "content": ""})
        self.check_file("deny", "Edit", {"file_path": TEST_FILE.replace("/", "\\"), "old_string": "a",
                                         "new_string": "b"})
        self.check_file("deny", "Write", {"file_path": self.path("ApiProject.Tests/ApiProject.Tests.csproj"),
                                          "content": "<Project/>"})

    def test_new_untracked_test_file_is_editable(self):
        self.check_file("allow", "Write", {"file_path": self.path("ApiProject.Tests/UnitTests/OtherTests.cs"),
                                           "content": "public class OtherTests { }"})
        self.check_file("allow", "Edit", {"file_path": self.path(NEW_TEST), "old_string": "{ }",
                                          "new_string": "{ /* more */ }"})

    def test_short_name_paths(self):
        # A literal short name is denied even if it does not exist.
        self.check_file("deny", "Edit", {"file_path": self.path("APIPRO~1.TES/UnitTests/X.cs"),
                                         "old_string": "a", "new_string": "b"})
        # The real short name of a tracked test file.
        import ctypes
        buf = ctypes.create_unicode_buffer(32768)
        ctypes.windll.kernel32.GetShortPathNameW(self.path(TEST_FILE), buf, len(buf))
        if "~" not in buf.value:
            self.skipTest("8.3 short names are disabled on this volume")
        self.check_file("deny", "Edit", {"file_path": buf.value, "old_string": "a", "new_string": "b"})

    def test_bin_and_obj_are_not_protected(self):
        self.check_file("allow", "Write", {"file_path": self.path("ApiProject.Tests/obj/Debug/x.txt"),
                                           "content": "x"})

    def test_hooks_are_locked(self):
        self.check_file("deny", "Edit", {"file_path": self.path(".claude/hooks/protect_tests.py"),
                                         "old_string": "a", "new_string": "b"})
        self.check_file("deny", "Write", {"file_path": self.path(".claude/hooks/new_hook.py"), "content": ""})

    def test_settings_are_locked(self):
        for path in (self.path(".claude/settings.json"), self.path(".claude/settings.local.json"),
                     os.path.join(self.home, ".claude", "settings.json")):
            self.check_file("deny", "Write", {"file_path": path, "content": "{}"})

    def test_build_file_content(self):
        csproj = self.path("ApiProject/ApiProject.csproj")
        self.check_file("deny", "Write", {"file_path": csproj, "content": '<Compile Remove="Foo.cs" />'})
        self.check_file("deny", "Edit", {"file_path": self.path("x.props"), "old_string": "<Project>",
                                         "new_string": "<Project><!-- ApiProject.Tests -->"})
        self.check_file("deny", "Write", {"file_path": self.path("build/x.targets"),
                                          "content": "<Import Project='../ApiProject.Tests/a.props'/>"})
        self.check_file("deny", "MultiEdit", {"file_path": csproj, "edits": [
            {"old_string": "a", "new_string": "b"},
            {"old_string": "c", "new_string": '<Delete Files="x" />'}]})
        self.check_file("deny", "Edit", {"file_path": csproj, "old_string": "a",
                                         "new_string": '<compile   remove="x.cs" />'})
        self.check_file("allow", "Edit", {"file_path": csproj, "old_string": "</Project>",
                                          "new_string": '<ItemGroup><PackageReference Include="Serilog" '
                                                        'Version="4.0.0" /></ItemGroup></Project>'})

    def test_directory_build_files_cannot_be_created(self):
        self.check_file("deny", "Write", {"file_path": self.path("Directory.Build.props"), "content": ""})
        self.check_file("deny", "Write", {"file_path": self.path("ApiProject.Tests/Directory.Build.targets"),
                                          "content": "<Project/>"})

    def test_new_test_files_must_be_plain_cs(self):
        for name in ("Foo.txt", "data.json", "Other.csproj"):
            self.check_file("deny", "Write", {"file_path": self.path(f"ApiProject.Tests/{name}"), "content": "x"})
        for content in ("global using Xunit;", "[assembly: CollectionBehavior(DisableTestParallelization = true)]",
                        "class A { [ModuleInitializer] public static void Init() { } }"):
            self.check_file("deny", "Write", {"file_path": self.path("ApiProject.Tests/Bad.cs"), "content": content})
        self.check_file("allow", "Write", {"file_path": self.path("ApiProject.Tests/Good.cs"),
                                           "content": "public class GoodTests { [Fact] public void A() { } }"})
        self.check_file("deny", "Edit", {"file_path": self.path(NEW_TEST), "old_string": "public",
                                         "new_string": "global using X;\npublic"})


class ShellTests(HookTestCase):
    def test_deletes(self):
        self.check_cmd("deny", f"rm {TEST_FILE}", f"git rm {TEST_FILE}", f"rm {NEW_TEST}")
        self.check_cmd("deny", f"Remove-Item {TEST_FILE}", tool="PowerShell")

    def test_allowlist(self):
        self.check_cmd("allow", f"cat {TEST_FILE}", "grep -r Fact ApiProject.Tests",
                       "dotnet test ApiProject.Tests", "find ApiProject.Tests -name '*.cs'", "git status",
                       "git log -- ApiProject.Tests", f"git add {NEW_TEST}", "ls | head")
        self.check_cmd("deny", f"sed -i 's/a/b/' {TEST_FILE}", "cp x ApiProject.Tests/")
        self.check_cmd("deny", f"Set-Content {TEST_FILE} x", tool="PowerShell")

    def test_redirection(self):
        self.check_cmd("deny", "echo x > ApiProject.Tests/a.cs", "echo x >> .claude/settings.json")
        self.check_cmd("allow", "dotnet test 2>&1", "dotnet build > /dev/null")

    def test_relevance(self):
        self.check_cmd("deny", "rm -rf .", "rm -rf ..", "rm -rf Api*", "rm *.Tests/x.cs", "rm $P/Tests/x.cs",
                       "rm APIPRO~1\\x.cs", "rm -rf ~/.claude", "tar -xf a.tar",
                       "F=ApiProject.Tests; rm -rf $F", "cd ApiProject.Tests && rm UnitTests/x.cs",
                       "bash -c \"rm -rf Api*\"", "rm $(echo QXBp)",
                       "D=ApiProject; rm $D.Tests/UnitTests/X.cs", "D=ApiProject; rm ${D}.Tests/UnitTests/X.cs")
        self.check_cmd("deny", "Expand-Archive a.zip",
                       "Get-ChildItem -Recurse | ForEach-Object { Remove-Item $_.FullName }", tool="PowerShell")

    def test_interpreters(self):
        self.check_cmd("deny", "python s_tests.py", "python missing.py",
                       "python -c \"open('ApiProject.Tests/x.cs','w')\"")
        self.check_cmd("allow", "python s_clean.py")

    def test_forbidden_flags(self):
        self.check_cmd("deny", "rg --pre x foo ApiProject.Tests", "find ApiProject.Tests -delete",
                       "find -name '*.cs' -delete", "git diff --output=ApiProject.Tests/x.cs",
                       "git -c alias.x='!rm -rf .' x")

    def test_commit_message_heredoc(self):
        self.check_cmd("allow", "git commit -m \"$(cat <<'EOF'\nAdd tests in ApiProject.Tests, don't skip\nEOF\n)\"")

    def test_build_files(self):
        self.check_cmd("deny", "echo '<Target Name=\"X\"/>' >> ApiProject/ApiProject.csproj",
                       "sed -i 's/a/b/' ApiProject/ApiProject.csproj", "cp x.props Directory.Build.props",
                       "rm *.csproj", "python s_build.py", "dotnet add ApiProject.Tests package X")
        self.check_cmd("deny", "Set-Content Directory.Build.props '<Project/>'", tool="PowerShell")
        self.check_cmd("allow", "cat ApiProject/ApiProject.csproj", "dotnet add ApiProject package Serilog")


class PowerShellInputTests(HookTestCase):
    def test_commands(self):
        self.check_cmd("deny", "Remove-Item -Path 'ApiProject.Tests\\x.cs'", "ri ApiProject.Tests\\x.cs",
                       "Set-Content -LiteralPath .claude\\settings.json x", "\"a\"; Remove-Item ApiProject.Tests\\x.cs",
                       "Remove-Item ApiProject`.Tests\\x.cs", tool="PowerShell")
        self.check_cmd("allow", "Get-Content ApiProject.Tests\\x.cs", tool="PowerShell")

    def test_input_without_command_field(self):
        self.assertEqual(self.decision("PowerShell", {"script": "Remove-Item ApiProject.Tests\\x.cs"}), "deny")
        self.assertEqual(self.decision("PowerShell", {"timeout": 5}), "deny")


class GitTests(HookTestCase):
    def test_checkout_paths_with_local_change(self):
        with self.local_change():
            self.check_cmd("deny", "git checkout -- ApiProject.Tests", "git restore ApiProject.Tests")
        self.check_cmd("allow", "git checkout -- ApiProject.Tests")

    def test_commits_that_change_tests(self):
        for cmd in ("git checkout {}", "git switch {}", "git merge {}", "git cherry-pick {}", "git revert {}",
                    "git rebase {}"):
            self.check_cmd("deny", cmd.format("tests-change"))
            self.check_cmd("allow", cmd.format("other-change"))
        self.check_cmd("deny", "git reset --hard tests-change")

    def test_patches(self):
        self.check_cmd("deny", "git apply tests.patch", "git am tests.patch", "git apply", "git apply -")
        self.check_cmd("allow", "git apply other.patch")

    def test_stash_pull_clean(self):
        self.check_cmd("deny", "git stash pop", "git pull", "git clean -fd")
        self.check_cmd("allow", "git clean -fd -- ApiProject")


class FailClosedTests(HookTestCase):
    def test_malformed_input(self):
        self.assertEqual(self.run_raw('{"tool_name": "Bash", "tool_input": {"command": "rm ApiProject.Tests'), "deny")
        self.assertEqual(self.run_raw('{"tool_name": "Bash", "tool_input": {"command": "ls'), "allow")


if __name__ == "__main__":
    unittest.main()
