#!/usr/bin/env python3
"""Claude Code PreToolUse hook that protects the tests, this hook, the settings and the build files.

Rules (test_protect_tests.py has an example of each):
* A file under ApiProject.Tests/ (outside bin/ and obj/) that git tracks is locked: no edit, no delete.
  A new untracked test file may be written with Edit/Write. It must be a .cs file, and it may not
  contain `global using`, `[assembly:` or `ModuleInitializer`.
* .claude/hooks/ and every settings*.json in the project's .claude/ and in ~/.claude/ are always locked.
* A build file (*.csproj, *.props, *.targets, Directory.Build.*) may not gain `ApiProject.Tests`,
  `Compile Remove` or `<Delete`, and a Directory.Build.* file may not be created.
* A Bash or PowerShell command that touches any of these goes through an allowlist. A git command
  that rewrites files is checked with git itself.

To deny an action, the hook prints a PreToolUse "deny" decision on stdout. To allow it, the hook
prints nothing. It always exits with 0.
"""
from __future__ import annotations

import fnmatch
import glob
import itertools
import json
import os
import posixpath
import re
import subprocess
import sys

GIT_TIMEOUT = 15
MAX_DEPTH = 6
MAX_SCRIPT_BYTES = 2_000_000
MAX_GLOB_MATCHES = 500
TESTS_DIR_NAME = "ApiProject.Tests"

FILE_TOOLS = {"Edit", "Write", "MultiEdit", "NotebookEdit"}
SHELL_TOOLS = {"Bash": False, "PowerShell": True}  # tool name -> PowerShell syntax?

TEST_CONTENT_RE = re.compile(r"global\s+using|\[\s*assembly\s*:|ModuleInitializer", re.IGNORECASE)
BUILD_CONTENT_RE = re.compile(r"ApiProject\.Tests|Compile\s+Remove|<\s*Delete", re.IGNORECASE)
SETTINGS_RE = re.compile(r"(?<![\w.-])settings[\w.-]*\.json")
BUILD_MENTION_RE = re.compile(r"\.(?:csproj|props|targets)\b|directory\.build\.")
VAR_RE = re.compile(r"(?:\$\{?[\w:]+\}?|%\w+%)[./\\]*(?:tests|hooks|settings)", re.IGNORECASE)
SHORT_NAME_RE = re.compile(r"~\d")
ASSIGN_RE = re.compile(r"^[A-Za-z_]\w*=")
REDIR_OP_RE = re.compile(r">>|>\||>&|>|<<<|<<-|<<|<&|<>|<")
HEREDOC_RE = re.compile(r"<<(-?)\s*(['\"]?)([A-Za-z_][\w.-]*)\2")
BUILD_SAMPLES = ("x.csproj", "x.props", "x.targets",
                 "directory.build.props", "directory.build.targets", "directory.build.rsp")
HOME_PREFIXES = ("~", "$home", "${home}", "$env:userprofile", "$env:home", "%userprofile%")

READ_CMDS = {"cat", "grep", "egrep", "fgrep", "rg", "ls", "head", "tail", "wc", "find", "sort",
             "get-content", "gc", "select-string", "sls", "get-childitem", "gci", "dir",
             "select-object", "select", "measure-object", "measure"}
LISTING_CMDS = {"ls", "dir", "gci", "get-childitem", "get-item", "gi"}
FIND_BAD_PREFIXES = ("-delete", "-exec", "-execdir", "-ok", "-okdir", "-fprint", "-fls")
ARCHIVE_CMDS = {"tar", "bsdtar", "unzip", "7z", "7za", "7zr", "gunzip", "expand-archive"}
CD_CMDS = {"cd", "chdir", "pushd", "set-location", "sl", "push-location"}
PREFIX_WORDS = {"{", "}", "!", "then", "do", "else", "elif", "if", "while", "until",
                "time", "nohup", "command", "builtin", "exec", "env", "sudo"}
SHELL_INTERPS = {"bash", "sh", "zsh", "dash", "ksh", "source"}
PS_INTERPS = {"pwsh", "powershell"}
PS_VALUE_FLAGS = {"-executionpolicy", "-ep", "-ex", "-workingdirectory", "-wd", "-configurationname",
                  "-settingsfile", "-outputformat", "-of", "-inputformat", "-if", "-windowstyle", "-w",
                  "-version", "-v"}
CODE_INTERPS = {"python": ("-c",), "py": ("-c",), "node": ("-e", "--eval", "-p", "--print"),
                "perl": ("-e", "-E"), "ruby": ("-e",)}
MODULE_FLAGS = {"python": ("-m",), "py": ("-m",), "node": ("-r", "--require", "--import"),
                "perl": ("-M",), "ruby": ("-r",)}
EVAL_NAMES = {"eval", "iex", "invoke-expression"}
ECHO_NAMES = {"echo", "printf", "write-output", "write-host"}
SAFE_GIT = {"status", "diff", "log", "show", "ls-files", "blame", "cat-file", "rev-parse", "add",
            "commit", "fetch", "push", "branch", "grep", "shortlog", "ls-tree", "rev-list", "reflog",
            "describe", "tag", "remote", "help", "version"}
SEQ_OPTS = {"--continue", "--abort", "--skip", "--quit"}
DANGEROUS_GIT_CONFIG = ("alias.", "core.")

ADVICE = "Fix the production code instead. If a protected file really must change, ask the user to change it."


# --------------------------------------------------------------------------- paths


def key(path: str) -> str:
    """A path in comparable form: normalized, forward slashes, lower case."""
    return os.path.normpath(path).replace("\\", "/").lower()


def under(k: str, base: str) -> bool:
    return k == base or k.startswith(base.rstrip("/") + "/")


def path_relates(k: str, ref: str) -> bool:
    """True when k is ref, inside ref, or a folder that contains ref. Either side may hold wildcards."""
    for a, b in zip(k.split("/"), ref.split("/")):
        if a == b or fnmatch.fnmatchcase(b, a) or fnmatch.fnmatchcase(a, b):
            continue
        return False
    return True


def has_wildcard(word: str) -> bool:
    return any(ch in word for ch in "*?[")


class Ctx:
    def __init__(self, project: str, home: str):
        self.project = os.path.normpath(project)
        self.home = os.path.normpath(home)
        self.tests = key(os.path.join(self.project, TESTS_DIR_NAME))
        self.tests_excluded = (self.tests + "/bin", self.tests + "/obj")
        self.hooks = key(os.path.join(self.project, ".claude", "hooks"))
        self.claude_dirs = (key(os.path.join(self.project, ".claude")), key(os.path.join(self.home, ".claude")))
        self.refs = (self.tests, self.hooks) + tuple(d + "/settings*.json" for d in self.claude_dirs)

    def to_abs(self, p: str, cwd: str) -> str:
        p = p.strip()
        low = p.lower()
        for pre in HOME_PREFIXES:
            if low == pre or low.startswith(pre + "/") or low.startswith(pre + "\\"):
                p = self.home + p[len(pre):]
                break
        if os.name == "nt":
            m = re.match(r"^/([a-zA-Z])(?=/|$)", p)
            if m:
                p = m.group(1) + ":" + (p[2:] or "/")
        return os.path.normpath(os.path.join(cwd, p))

    def in_tests(self, k: str) -> bool:
        return under(k, self.tests) and not any(under(k, x) for x in self.tests_excluded)

    def in_hooks(self, k: str) -> bool:
        return under(k, self.hooks)

    def is_settings(self, k: str) -> bool:
        folder, _, name = k.rpartition("/")
        return folder in self.claude_dirs and fnmatch.fnmatchcase(name, "settings*.json")

    @staticmethod
    def is_build(k: str) -> bool:
        name = k.rpartition("/")[2]
        return name.endswith((".csproj", ".props", ".targets")) or name.startswith("directory.build.")

    def shell_protected(self, k: str) -> bool:
        return self.in_tests(k) or self.in_hooks(k) or self.is_settings(k)

    git_protected = shell_protected

    def relates(self, k: str) -> bool:
        return any(path_relates(k, r) for r in self.refs)

    def in_protected_dir(self, k: str) -> bool:
        return under(k, self.tests) or under(k, self.hooks)

    def is_tracked(self, path: str) -> bool:
        r = subprocess.run(["git", "ls-files", "--error-unmatch", "--", path], cwd=self.project,
                           capture_output=True, timeout=GIT_TIMEOUT)
        if r.returncode == 0:
            return True
        err = r.stderr.decode("utf-8", "replace")
        if "did not match any file" in err:
            return False
        raise RuntimeError(f"git ls-files failed: {err.strip()[:200]}")

    def classify_word(self, word: str, cwd: str) -> tuple[bool, bool]:
        """(touches a protected path or a folder above one, touches a build file)"""
        try:
            p = self.to_abs(word, cwd)
        except (ValueError, OSError):
            return False, False
        k = key(p)
        test, build = self.relates(k), self.is_build(k)
        if has_wildcard(word):
            name = k.rpartition("/")[2]
            if any(fnmatch.fnmatchcase(s, name) for s in BUILD_SAMPLES):
                build = True
            try:
                for match in itertools.islice(glob.iglob(p), MAX_GLOB_MATCHES):
                    mk = key(match)
                    test = test or self.relates(mk)
                    build = build or self.is_build(mk)
            except (OSError, ValueError, re.error):
                pass
        return test, build


def norm_text(text: str) -> str:
    return re.sub(r"/+", "/", text.lower().replace("\\", "/"))


def mentions_protected(text: str) -> bool:
    t = norm_text(text)
    return "apiproject.tests" in t or ".claude/hooks" in t or bool(SETTINGS_RE.search(t))


def mentions_build(text: str) -> bool:
    return bool(BUILD_MENTION_RE.search(norm_text(text)))


def suspicious(text: str) -> bool:
    return bool(VAR_RE.search(text) or SHORT_NAME_RE.search(text))


# --------------------------------------------------------------------------- Edit / Write


def new_contents(tool: str, ti: dict) -> list[str]:
    if tool == "Write":
        values = [ti.get("content")]
    elif tool == "Edit":
        values = [ti.get("new_string")]
    elif tool == "MultiEdit":
        values = [e.get("new_string") for e in ti.get("edits") or [] if isinstance(e, dict)]
    else:
        values = [ti.get("new_source")]
    return [v for v in values if isinstance(v, str)]


def real_path(p: str) -> str:
    """The real path, with Windows short names expanded. For a new file, the parent folder is resolved."""
    if os.path.exists(p):
        return os.path.realpath(p)
    parent, name = os.path.split(p)
    return os.path.join(os.path.realpath(parent), name)


def check_file_tool(tool: str, ti: dict, cwd: str, ctx: Ctx) -> str | None:
    path = ti.get("notebook_path") if tool == "NotebookEdit" else ti.get("file_path")
    if not isinstance(path, str) or not path.strip():
        return None
    if SHORT_NAME_RE.search(path):
        return (f"protect_tests: {path} uses a Windows short name (such as ~1), which can hide a "
                "protected path. Use the full path.")
    p = real_path(ctx.to_abs(path, cwd))
    k = key(p)
    if ctx.in_hooks(k):
        return f"protect_tests: {path} is in .claude/hooks, which is locked. Only the user may change the hooks."
    if ctx.is_settings(k):
        return f"protect_tests: {path} is a Claude Code settings file, which is locked. Ask the user to change it."
    contents = new_contents(tool, ti)
    if ctx.is_build(k):
        name = k.rpartition("/")[2]
        if name.startswith("directory.build.") and not os.path.exists(p):
            return (f"protect_tests: creating {os.path.basename(p)} is blocked, because a Directory.Build file "
                    "changes how every project builds, including the tests. Ask the user.")
        for c in contents:
            m = BUILD_CONTENT_RE.search(c)
            if m:
                return (f"protect_tests: the new content for {path} contains `{m.group(0)}`, which could remove "
                        "or delete tests from the build. Ask the user.")
    if ctx.in_tests(k):
        if ctx.is_tracked(p):
            return (f"protect_tests: {path} is a committed test file (git ls-files lists it), so it is locked. "
                    + ADVICE)
        if not k.endswith(".cs"):
            return f"protect_tests: only new .cs files may be created under {TESTS_DIR_NAME}; {path} is not one."
        for c in contents:
            m = TEST_CONTENT_RE.search(c)
            if m:
                return (f"protect_tests: the new test code contains `{m.group(0)}`, which can change how every test "
                        "runs. Write a normal test class, or ask the user.")
    return None


# --------------------------------------------------------------------------- shell lexer


class ParseError(Exception):
    pass


class Segment:
    def __init__(self):
        self.words: list[str] = []
        self.redirs: list[tuple[str, str]] = []
        self.subs: list[str] = []      # bodies of $(...), `...`, <(...), @(...)
        self.stdin = ""                # heredoc / here-string text
        self.raw = ""
        self.sep: str | None = None


def _skip_single(cmd: str, i: int) -> int:
    j = cmd.find("'", i + 1)
    if j < 0:
        raise ParseError("unterminated single quote")
    return j + 1


def _skip_double(cmd: str, i: int, ps: bool) -> int:
    esc = "`" if ps else "\\"
    n = len(cmd)
    while i < n:
        c = cmd[i]
        if c == esc:
            i += 2
            continue
        if c == '"':
            return i + 1
        if c == "$" and i + 1 < n and cmd[i + 1] == "(":
            i = _skip_parens(cmd, i + 1, ps)
            continue
        i += 1
    raise ParseError("unterminated double quote")


def _read_heredocs(cmd: str, i: int, pending: list[tuple[str, bool]]) -> tuple[int, list[str]]:
    bodies = []
    for delim, strip_tabs in pending:
        lines = []
        while True:
            if i >= len(cmd):
                raise ParseError(f"heredoc {delim} is not closed")
            j = cmd.find("\n", i)
            line = cmd[i:] if j < 0 else cmd[i:j]
            i = len(cmd) if j < 0 else j + 1
            check = line.lstrip("\t") if strip_tabs else line
            if check.rstrip("\r") == delim:
                break
            lines.append(line)
        bodies.append("\n".join(lines))
    return i, bodies


def _skip_parens(cmd: str, i: int, ps: bool) -> int:
    """cmd[i] is '('. Returns the index after the matching ')'."""
    esc = "`" if ps else "\\"
    n = len(cmd)
    depth = 0
    pending: list[tuple[str, bool]] = []
    while i < n:
        c = cmd[i]
        if c == esc and i + 1 < n:
            i += 2
            continue
        if c == "'":
            i = _skip_single(cmd, i)
            continue
        if c == '"':
            i = _skip_double(cmd, i + 1, ps)
            continue
        if not ps and c == "`":
            j = cmd.find("`", i + 1)
            if j < 0:
                raise ParseError("unterminated backtick")
            i = j + 1
            continue
        if not ps and c == "<" and not cmd.startswith("<<<", i):
            m = HEREDOC_RE.match(cmd, i)
            if m:
                pending.append((m.group(3), m.group(1) == "-"))
                i = m.end()
                continue
        if c == "\n" and pending:
            i, _ = _read_heredocs(cmd, i + 1, pending)
            pending = []
            continue
        if c == "(":
            depth += 1
        elif c == ")":
            depth -= 1
            if depth == 0:
                return i + 1
        i += 1
    raise ParseError("unbalanced parenthesis")


class _Lexer:
    def __init__(self, cmd: str, ps: bool):
        self.cmd, self.ps = cmd, ps
        self.esc = "`" if ps else "\\"
        self.segs: list[Segment] = []
        self.seg = Segment()
        self.start = 0
        self.word: list[str] = []
        self.in_word = False
        self.pending_op: str | None = None
        self.heredocs: list[tuple[str, bool, Segment]] = []

    def end_word(self):
        if not self.in_word:
            return
        text = "".join(self.word)
        self.word, self.in_word = [], False
        op, self.pending_op = self.pending_op, None
        if op is None:
            self.seg.words.append(text)
        elif op in ("<<", "<<-"):
            self.heredocs.append((text, op == "<<-", self.seg))
        elif op == "<<<":
            self.seg.stdin += text + "\n"
        else:
            self.seg.redirs.append((op, text))

    def end_segment(self, sep: str | None, end: int):
        self.end_word()
        if self.pending_op is not None:
            raise ParseError("redirection without a target")
        self.seg.raw = self.cmd[self.start:end]
        self.seg.sep = sep
        if self.seg.words or self.seg.redirs or self.seg.stdin or self.seg.subs:
            self.segs.append(self.seg)
        self.seg = Segment()

    def add_sub(self, i: int, end: int, inner_start: int, inner_end: int) -> int:
        self.seg.subs.append(self.cmd[inner_start:inner_end])
        self.word.append(self.cmd[i:end])
        self.in_word = True
        return end

    def read_double(self, i: int) -> int:
        cmd, n = self.cmd, len(self.cmd)
        self.in_word = True
        while True:
            if i >= n:
                raise ParseError("unterminated double quote")
            c = cmd[i]
            if c == '"':
                if self.ps and i + 1 < n and cmd[i + 1] == '"':
                    self.word.append('"')
                    i += 2
                    continue
                return i + 1
            if c == self.esc and i + 1 < n and (self.ps or cmd[i + 1] in '$`"\\\n'):
                self.word.append(cmd[i + 1])
                i += 2
                continue
            if c == "$" and i + 1 < n and cmd[i + 1] == "(":
                end = _skip_parens(cmd, i + 1, self.ps)
                self.seg.subs.append(cmd[i + 2:end - 1])
                self.word.append(cmd[i:end])
                i = end
                continue
            if not self.ps and c == "`":
                j = cmd.find("`", i + 1)
                if j < 0:
                    raise ParseError("unterminated backtick")
                self.seg.subs.append(cmd[i + 1:j])
                self.word.append(cmd[i:j + 1])
                i = j + 1
                continue
            self.word.append(c)
            i += 1

    def run(self) -> list[Segment]:
        cmd, n, ps = self.cmd, len(self.cmd), self.ps
        i = 0
        while i < n:
            c = cmd[i]
            nxt = cmd[i + 1] if i + 1 < n else ""
            if ps and c == "@" and nxt in ("'", '"') and cmd[i + 2:i + 3] in ("\n", "\r"):
                close = "\n" + nxt + "@"
                j = cmd.find(close, i + 2)
                if j < 0:
                    raise ParseError("unterminated here-string")
                self.word.append(cmd[i + 2:j].lstrip("\r\n"))
                self.in_word = True
                i = j + len(close)
                continue
            if (c == "$" or (ps and c == "@") or (not ps and c in "<>")) and nxt == "(":
                end = _skip_parens(cmd, i + 1, ps)
                i = self.add_sub(i, end, i + 2, end - 1)
                continue
            if not ps and c == "`":
                j = cmd.find("`", i + 1)
                if j < 0:
                    raise ParseError("unterminated backtick")
                i = self.add_sub(i, j + 1, i + 1, j)
                continue
            if c == "'":
                j = _skip_single(cmd, i)
                self.word.append(cmd[i + 1:j - 1])
                self.in_word = True
                i = j
                continue
            if c == '"':
                i = self.read_double(i + 1)
                continue
            if c == self.esc and nxt:
                if nxt == "\n":
                    i += 2
                    continue
                self.word.append(nxt)
                self.in_word = True
                i += 2
                continue
            if c in " \t\r":
                self.end_word()
                i += 1
                continue
            if c == "#" and not self.in_word:
                j = cmd.find("\n", i)
                i = n if j < 0 else j
                continue
            if c in "\n;()":
                self.end_segment("\n" if c == "\n" else ";", i)
                i += 1
                if c == "\n" and self.heredocs:
                    i, bodies = _read_heredocs(cmd, i, [(d, s) for d, s, _ in self.heredocs])
                    for (_, _, seg), body in zip(self.heredocs, bodies):
                        seg.stdin += body + "\n"
                    self.heredocs = []
                self.start = i
                continue
            if c == "&":
                if nxt == "&":
                    self.end_segment("&&", i)
                    i += 2
                    self.start = i
                    continue
                if not ps and nxt == ">":
                    self.end_word()
                    op = "&>>" if cmd.startswith("&>>", i) else "&>"
                    self.pending_op = op
                    i += len(op)
                    continue
                if ps and not self.in_word and not self.seg.words:
                    self.seg.words.append("&")  # PowerShell call operator
                    i += 1
                    continue
                self.end_segment("&", i)
                i += 1
                self.start = i
                continue
            if c == "|":
                if nxt == "|":
                    self.end_segment("||", i)
                    i += 2
                else:
                    self.end_segment("|", i)
                    i += 2 if nxt == "&" else 1
                self.start = i
                continue
            if c in "<>":
                if self.in_word and re.fullmatch(r"\d+|\*", "".join(self.word)):
                    self.word, self.in_word = [], False  # a file descriptor, as in 2> or *>
                else:
                    self.end_word()
                if self.pending_op is not None:
                    raise ParseError("redirection without a target")
                m = REDIR_OP_RE.match(cmd, i)
                self.pending_op = m.group(0)
                i = m.end()
                continue
            self.word.append(c)
            self.in_word = True
            i += 1
        self.end_segment(None, n)
        if self.heredocs:
            raise ParseError("heredoc is not closed")
        return self.segs


# --------------------------------------------------------------------------- shell analysis


class SegInfo:
    __slots__ = ("seg", "name", "cmdw", "args", "cwd", "test_rel", "build_rel")


def cmd_name(word: str) -> str:
    name = word.replace("\\", "/").rsplit("/", 1)[-1].lower()
    if name.endswith(".exe"):
        name = name[:-4]
    if re.fullmatch(r"python[\d.]*", name):
        name = "python"
    return name


def is_read(name: str, args: list[str]) -> bool:
    if name not in READ_CMDS:
        return False
    if name == "find":
        return not any(a.startswith(FIND_BAD_PREFIXES) for a in args)
    if name == "rg":
        return not any(a == "--pre" or a.startswith(("--pre=", "--pre-glob")) for a in args)
    if name == "sort":
        return not any(a.startswith("--output") or (a.startswith("-") and not a.startswith("--") and "o" in a)
                       for a in args)
    return True


def dotnet_basic(name: str, args: list[str]) -> bool:
    return name == "dotnet" and bool(args) and args[0].lower() in ("build", "test", "restore")


def dotnet_package(name: str, args: list[str]) -> bool:
    return (name == "dotnet" and len(args) >= 2 and args[0].lower() in ("add", "remove")
            and any(a.lower() in ("package", "reference") for a in args[1:3]))


def interpreter_inputs(name, cmdw, args, seg, cwd, ps, ctx):
    """Code that the command runs: (texts to scan, (code, is_powershell) to analyze as commands, unreadable)."""
    texts: list[str] = []
    nested: list[tuple[str, bool]] = []
    unreadable = False

    def read(path):
        try:
            with open(ctx.to_abs(path, cwd), "rb") as f:
                return f.read(MAX_SCRIPT_BYTES).decode("utf-8", "replace")
        except (OSError, ValueError):
            return None

    def script(path, mode):
        nonlocal unreadable
        text = read(path)
        if text is None:
            unreadable = True
            return
        texts.append(text)
        if mode is not None:
            nested.append((text, mode))

    def inline(code, mode):
        texts.append(code)
        if mode is not None:
            nested.append((code, mode))

    stdin = seg.stdin
    for op, target in seg.redirs:
        if op == "<":
            text = read(target)
            if text is not None:
                stdin += text

    ext = os.path.splitext(name)[1]
    if ext == ".sh":
        script(cmdw, False)
    elif ext in (".ps1", ".psm1"):
        script(cmdw, True)
    elif ext in (".py", ".js", ".pl", ".rb", ".cmd", ".bat"):
        script(cmdw, None)
    elif name in SHELL_INTERPS or (not ps and name == "."):
        found = False
        for i, a in enumerate(args):
            if a == "-c":
                if i + 1 < len(args):
                    inline(args[i + 1], False)
                found = True
                break
            if a.startswith(("-", "+")):
                continue
            script(a, False)
            found = True
            break
        if not found and stdin:
            inline(stdin, False)
    elif name in PS_INTERPS:
        found = False
        i = 0
        while i < len(args):
            a, al = args[i], args[i].lower()
            if al in ("-file", "-f"):
                if i + 1 < len(args):
                    script(args[i + 1], True)
                else:
                    unreadable = True
                found = True
                break
            if al in ("-command", "-c"):
                inline(" ".join(args[i + 1:]), True)
                found = True
                break
            if al in ("-encodedcommand", "-e", "-ec", "-enc"):
                unreadable = found = True
                break
            if al in PS_VALUE_FLAGS:
                i += 2
                continue
            if a.startswith("-"):
                i += 1
                continue
            if al.endswith(".ps1"):
                script(a, True)
            else:
                inline(" ".join(args[i:]), True)
            found = True
            break
        if not found and stdin:
            inline(stdin, True)
    elif name == "cmd":
        for i, a in enumerate(args):
            if a.lower() in ("/c", "/k", "/r"):
                inline(" ".join(args[i + 1:]), False)
                break
    elif name in CODE_INTERPS:
        found = False
        i = 0
        while i < len(args):
            a = args[i]
            if a in CODE_INTERPS[name]:
                if i + 1 < len(args):
                    inline(args[i + 1], None)
                found = True
                break
            if a.startswith(MODULE_FLAGS.get(name, ())):
                unreadable = found = True
                break
            if name in ("python", "py") and a in ("-W", "-X"):
                i += 2
                continue
            if a == "-":
                break
            if a.startswith("-"):
                i += 1
                continue
            script(a, None)
            found = True
            break
        if not found and stdin:
            inline(stdin, None)
    elif name == "dotnet" and args and args[0].lower() == "script":
        if len(args) > 1:
            script(args[1], None)
        else:
            unreadable = True
    elif name in EVAL_NAMES:
        inline(" ".join(args), ps)
    return texts, nested, unreadable


def _inspect(seg: Segment, state: dict, ps: bool, ctx: Ctx, depth: int):
    cwd = state["cwd"]
    words = seg.words
    idx = 0
    while idx < len(words):
        w = words[idx]
        if w.lower() in PREFIX_WORDS or (ps and w in ("&", ".")) or (not ps and ASSIGN_RE.match(w)):
            idx += 1
            continue
        break
    info = SegInfo()
    info.seg, info.cwd = seg, cwd
    info.cmdw = words[idx] if idx < len(words) else ""
    info.args = words[idx + 1:]
    info.name = cmd_name(info.cmdw) if info.cmdw else ""
    name, args = info.name, info.args

    test_rel = state["unknown"] or ctx.in_protected_dir(key(cwd))
    build_rel = False
    for text in [seg.raw, " ".join(words)] + [t for _, t in seg.redirs]:
        test_rel = test_rel or mentions_protected(text) or suspicious(text)
        build_rel = build_rel or mentions_build(text)

    path_words = [w for w in words if w and not w.startswith("-") and "\n" not in w and len(w) < 1024]
    if name == "find":
        roots = list(itertools.takewhile(lambda a: not a.startswith("-") and a not in ("(", "!", ")"), args))
        if not roots:
            path_words.append(".")
    elif name in LISTING_CMDS:
        path_words.append(".")
    for w in path_words:
        t, b = ctx.classify_word(w, cwd)
        test_rel, build_rel = test_rel or t, build_rel or b
    if name in ARCHIVE_CMDS:
        test_rel = True

    for inner in seg.subs:
        reason = analyze_shell(inner, cwd, ps, ctx, depth + 1)
        if reason:
            return reason

    texts, nested, unreadable = interpreter_inputs(name, info.cmdw, args, seg, cwd, ps, ctx)
    test_rel = test_rel or unreadable
    for text in texts:
        test_rel = test_rel or mentions_protected(text) or suspicious(text)
        build_rel = build_rel or mentions_build(text)
    for code, mode in nested:
        reason = analyze_shell(code, cwd, mode, ctx, depth + 1)
        if reason:
            return reason

    if name in CD_CMDS:
        target = next((a for a in args if not a.startswith("-")), None)
        if seg.subs or target == "-" or (target and any(ch in target for ch in "$`%*?")):
            state["unknown"] = True
        elif target is None:
            state["cwd"] = ctx.home
        else:
            state["cwd"] = ctx.to_abs(target, cwd)

    info.test_rel, info.build_rel = test_rel, build_rel
    return info


def _decide(x: SegInfo, test_rel: bool, build_rel: bool, ctx: Ctx) -> str | None:
    for op, target in x.seg.redirs:
        if op in ("<", "<&", "<<", "<<-", "<<<") or re.fullmatch(r"\d+|-", target):
            continue
        k = key(ctx.to_abs(target, x.cwd))
        if ctx.shell_protected(k) or ctx.is_build(k):
            return (f"protect_tests: the command redirects output into {target}, which is protected "
                    "(a test, a hook, a settings file or a build file). " + ADVICE)
    name, args = x.name, x.args
    if name == "git":
        return git_check(args, x.cwd, test_rel or build_rel, bool(x.seg.subs), ctx)
    allowed = is_read(name, args) or dotnet_basic(name, args)
    if not name:
        if test_rel or build_rel:
            return "protect_tests: the command stores a protected path in a variable, which can't be checked. " + ADVICE
        return None
    if test_rel or build_rel:
        if name in EVAL_NAMES or x.seg.subs:
            return ("protect_tests: a command that touches protected files uses eval or a command substitution, "
                    "which can't be checked. Run the commands one by one.")
        if allowed or (not test_rel and dotnet_package(name, args)):
            return None
        if test_rel:
            return (f"protect_tests: `{x.cmdw}` is not allowed on committed tests, .claude/hooks or the settings. "
                    "Only read commands (cat, grep, rg, ls, head, tail, wc, find, Get-Content, Select-String, "
                    "Get-ChildItem), dotnet build/test/restore and checked git commands may touch them. "
                    "New test files are written with Edit/Write. " + ADVICE)
        return (f"protect_tests: `{x.cmdw}` is not allowed on build files (*.csproj, *.props, *.targets, "
                "Directory.Build.*). Use read commands, dotnet build/test/restore, or dotnet add/remove "
                "package|reference, or edit the file with Edit.")
    if x.seg.subs and not (allowed or name in CD_CMDS or name in ECHO_NAMES):
        return (f"protect_tests: `{x.cmdw}` gets its arguments from a command substitution, which can't be "
                "checked. Run the inner command first, then use its result.")
    return None


def analyze_shell(cmd: str, cwd: str, ps: bool, ctx: Ctx, depth: int = 0) -> str | None:
    if depth > MAX_DEPTH:
        return "protect_tests: the command nests shells or substitutions too deeply to check."
    segs = _Lexer(cmd, ps).run()
    state = {"cwd": cwd, "unknown": False}
    groups, cur = [], []
    for s in segs:
        cur.append(s)
        if s.sep != "|":
            groups.append(cur)
            cur = []
    if cur:
        groups.append(cur)
    for group in groups:  # a pipeline is relevant as a whole
        infos = []
        for s in group:
            r = _inspect(s, state, ps, ctx, depth)
            if isinstance(r, str):
                return r
            infos.append(r)
        test_rel = any(x.test_rel for x in infos)
        build_rel = any(x.build_rel for x in infos)
        for x in infos:
            reason = _decide(x, test_rel, build_rel, ctx)
            if reason:
                return reason
    return None


def iter_strings(value):
    if isinstance(value, str):
        yield value
    elif isinstance(value, dict):
        for v in value.values():
            yield from iter_strings(v)
    elif isinstance(value, list):
        for v in value:
            yield from iter_strings(v)


def check_shell(tool: str, ti, cwd: str, ctx: Ctx) -> str | None:
    cmd = ti.get("command") if isinstance(ti, dict) else None
    if not isinstance(cmd, str):
        strings = list(iter_strings(ti))
        if not strings:
            return f"protect_tests: no command was found in the {tool} input, so it can't be checked."
        cmd = "\n".join(strings)
    return analyze_shell(cmd, cwd, SHELL_TOOLS[tool], ctx)


# --------------------------------------------------------------------------- git


class GitError(Exception):
    pass


class _Git:
    def __init__(self, cwd: str, ctx: Ctx):
        self.cwd, self.ctx = cwd, ctx
        self.top = os.path.normpath(self.run("rev-parse", "--show-toplevel").strip())

    def _exec(self, args):
        env = dict(os.environ, GIT_TERMINAL_PROMPT="0")
        return subprocess.run(["git", "-c", "core.quotepath=off", *args], cwd=self.cwd,
                              capture_output=True, timeout=GIT_TIMEOUT, env=env)

    def run(self, *args) -> str:
        r = self._exec(args)
        if r.returncode != 0:
            err = r.stderr.decode("utf-8", "replace").strip()[:300]
            raise GitError(f"`git {' '.join(args)}` failed: {err}")
        return r.stdout.decode("utf-8", "replace")

    def ok(self, *args) -> bool:
        return self._exec(args).returncode == 0

    def z(self, *args) -> list[str]:
        return [x for x in self.run(*args).split("\0") if x.strip()]

    def protected(self, names) -> list[str]:
        return [n for n in names if self.ctx.git_protected(key(os.path.join(self.top, n.strip())))]

    def diff(self, *args) -> list[str]:
        return self.protected(self.z("diff", "--name-only", "--no-renames", "-z", *args))

    def local(self) -> list[str]:
        return self.diff("HEAD")

    def is_rev(self, rev: str) -> bool:
        return self.ok("rev-parse", "--verify", "--quiet", rev + "^{commit}")

    def resolve_rev(self, rev: str) -> str | None:
        if self.is_rev(rev):
            return rev
        refs = self.run("for-each-ref", "--format=%(refname)", f"refs/remotes/*/{rev}").split()
        return refs[0] if refs else None


def split_args(rest, value_opts=()):
    opts: dict[str, object] = {}
    pre: list[str] = []
    post: list[str] = []
    dd = False
    i = 0
    while i < len(rest):
        a = rest[i]
        if dd:
            post.append(a)
        elif a == "--":
            dd = True
        elif a == "-":
            pre.append(a)
        elif a.startswith("--") and "=" in a:
            k, v = a.split("=", 1)
            opts[k] = v
        elif a in value_opts and i + 1 < len(rest):
            opts[a] = rest[i + 1]
            i += 1
        elif a.startswith("-"):
            opts[a] = True
        else:
            pre.append(a)
        i += 1
    return opts, pre, post, dd


def _blocked(what: str, names) -> str | None:
    names = sorted(set(names))
    if not names:
        return None
    shown = ", ".join(names[:5]) + (" ..." if len(names) > 5 else "")
    return (f"protect_tests: `git {what}` would change protected files ({shown}). Committed tests, "
            ".claude/hooks and the settings are locked; ask the user to run this command.")


def _paths_touch_protected(g: _Git, paths) -> bool:
    for p in paths:
        if p.startswith(":") or has_wildcard(p):
            return True
        if g.ctx.relates(key(g.ctx.to_abs(p, g.cwd))):
            return True
    return False


def _switch(g: _Git, rev: str, what: str):
    return _blocked(what, g.local() + g.diff("HEAD", rev))


def g_checkout(g, rest):
    opts, pre, post, dd = split_args(rest, {"-b", "-B", "--orphan", "--conflict"})
    if {"-b", "-B", "--orphan"} & set(opts):
        return _switch(g, pre[0], "checkout") if pre else None
    if dd:
        rev, paths = (pre[0] if pre else None), post
    else:
        rev, paths = None, pre
        if pre:
            r = g.resolve_rev("@{-1}" if pre[0] == "-" else pre[0])
            if r:
                rev, paths = r, pre[1:]
    if paths:
        if not _paths_touch_protected(g, paths):
            return None
        return _blocked("checkout", g.diff(*([rev] if rev else []), "--", *paths))
    return _switch(g, rev, "checkout") if rev else None


def g_switch(g, rest):
    opts, pre, _, _ = split_args(rest, {"-c", "-C", "--create", "--force-create", "--orphan"})
    if "--orphan" in opts:
        return _blocked("switch --orphan", g.protected(g.z("ls-files", "-z")))
    if {"-c", "-C", "--create", "--force-create"} & set(opts):
        return _switch(g, pre[0], "switch") if pre else None
    if not pre:
        return None
    target = "@{-1}" if pre[0] == "-" else pre[0]
    rev = g.resolve_rev(target)
    if rev is None:
        raise GitError(f"unknown branch {target}")
    return _switch(g, rev, "switch")


def g_restore(g, rest):
    opts, pre, post, _ = split_args(rest, {"-s", "--source"})
    paths = pre + post
    if not paths or not _paths_touch_protected(g, paths):
        return None
    src = opts.get("--source", opts.get("-s"))
    return _blocked("restore", g.diff(src if isinstance(src, str) else "HEAD", "--", *paths))


def g_reset(g, rest):
    _, pre, post, _ = split_args(rest)
    rev, paths = "HEAD", pre + post
    if pre and g.is_rev(pre[0]):
        rev, paths = pre[0], pre[1:] + post
    return _blocked("reset", g.diff(rev, "--", *paths) if paths else g.diff(rev))


def g_stash(g, rest):
    if rest and not rest[0].startswith("-"):
        sub, args = rest[0].lower(), rest[1:]
    else:
        sub, args = "push", rest
    if sub in ("pop", "apply", "branch"):
        _, pre, _, _ = split_args(args)
        if sub == "branch":
            pre = pre[1:]
        ref = pre[0] if pre else "stash@{0}"
        if ref.isdigit():
            ref = f"stash@{{{ref}}}"
        names = g.local() + g.diff(f"{ref}^1", ref)
        if sub == "branch":
            names += g.diff("HEAD", f"{ref}^1")
        if g.ok("rev-parse", "--verify", "--quiet", f"{ref}^3"):
            names += g.protected(g.z("ls-tree", "-r", "--name-only", "-z", f"{ref}^3"))
        return _blocked(f"stash {sub}", names)
    if sub in ("push", "save"):
        return _blocked("stash", g.local())
    return None


def _g_pick(what):
    def handler(g, rest):
        opts, pre, _, _ = split_args(rest, {"-m", "--mainline", "-X", "--strategy-option", "-s", "--strategy"})
        names = g.local()
        if not SEQ_OPTS & set(opts) and pre:
            for commit in g.run("rev-list", "--no-walk", *pre, "--").split():
                names += g.protected(g.z("diff-tree", "-r", "--root", "-m", "--no-commit-id",
                                         "--name-only", "-z", commit))
        return _blocked(what, names)
    return handler


def g_merge(g, rest):
    opts, pre, _, _ = split_args(rest, {"-m", "-F", "--file", "-s", "--strategy", "-X",
                                        "--strategy-option", "--into-name", "--cleanup"})
    names = g.local()
    if not SEQ_OPTS & set(opts):
        for rev in pre or ["@{upstream}"]:
            names += g.diff(f"HEAD...{rev}")
    return _blocked("merge", names)


def g_rebase(g, rest):
    opts, pre, _, _ = split_args(rest, {"--onto", "-x", "--exec", "-s", "--strategy", "-X", "--strategy-option"})
    if "-x" in opts or "--exec" in opts:
        return "protect_tests: `git rebase --exec` runs commands that can't be checked; ask the user to run it."
    names = g.local()
    if not (SEQ_OPTS | {"--edit-todo"}) & set(opts):
        onto = opts.get("--onto") if isinstance(opts.get("--onto"), str) else None
        if len(pre) > 1:
            names += g.diff("HEAD", pre[1])
        if "--root" in opts and not pre:
            if onto:
                names += g.diff("HEAD", onto)
        else:
            upstream = pre[0] if pre else "@{upstream}"
            base = g.run("merge-base", "HEAD", upstream).strip()
            names += g.diff(base, onto or upstream)
    return _blocked("rebase", names)


def g_pull(g, rest):
    if any(a.startswith("--upload-pack") for a in rest):
        return "protect_tests: `git pull --upload-pack` runs a command that can't be checked; ask the user."
    _, pre, _, _ = split_args(rest, {"-s", "--strategy", "-X", "--strategy-option", "--depth", "--deepen",
                                     "--shallow-since", "--shallow-exclude", "-j", "--jobs", "-o",
                                     "--server-option", "--negotiation-tip"})
    g.run("fetch", *pre)
    rev = "FETCH_HEAD" if pre else "@{upstream}"
    if not g.is_rev(rev):
        return ("protect_tests: can't tell what `git pull` would bring in (is there an upstream branch?), "
                "so it is blocked; ask the user to run it.")
    return _blocked("pull", g.local() + g.diff(f"HEAD...{rev}"))


def patch_paths(text: str, strip: int) -> list[str]:
    def cut(name):
        name = name.strip().strip('"')
        parts = name.split("/")
        return "/".join(parts[strip:]) if len(parts) > strip else parts[-1]

    out = []
    for line in text.splitlines():
        if line.startswith("diff --git "):
            parts = line[len("diff --git "):].split(" ")
            if len(parts) >= 2:
                out += [cut(parts[0]), cut(parts[-1])]
        elif line.startswith(("--- ", "+++ ")):
            name = line[4:].split("\t")[0].strip()
            if name and name != "/dev/null":
                out.append(cut(name))
        elif line.startswith(("rename from ", "rename to ", "copy from ", "copy to ")):
            out.append(line.split(" ", 2)[2].strip().strip('"'))
    return [p for p in out if p]


def _g_patch(what):
    def handler(g, rest):
        opts, pre, post, _ = split_args(rest, {"--directory", "--exclude", "--include", "-C", "--whitespace",
                                               "--patch-format", "--resolvemsg", "--build-fake-ancestor"})
        flags = set(opts)
        if what == "am":
            if flags & {"--continue", "--skip", "--resolved", "-r", "--retry"}:
                return "protect_tests: `git am` would apply a patch that can't be checked; ask the user to run it."
            if flags & {"--abort", "--quit"}:
                return _blocked("am", g.local())
            if "--show-current-patch" in flags:
                return None
        elif flags & {"--check", "--stat", "--numstat", "--summary"} and "--apply" not in flags:
            return None
        files = pre + post
        if not files or "-" in files:
            return f"protect_tests: `git {what}` reads the patch from stdin, which can't be checked. Pass a patch file."
        strip = 1
        for flag in flags:
            m = re.fullmatch(r"-p(\d+)", flag)
            if m:
                strip = int(m.group(1))
        directory = opts.get("--directory")
        directory = directory.replace("\\", "/") if isinstance(directory, str) else ""
        hits = []
        for f in files:
            try:
                with open(g.ctx.to_abs(f, g.cwd), "rb") as fh:
                    text = fh.read(MAX_SCRIPT_BYTES).decode("utf-8", "replace")
            except OSError:
                return f"protect_tests: can't read the patch {f}, so `git {what}` is blocked."
            paths = patch_paths(text, strip)
            if not paths:
                return f"protect_tests: no file paths were found in the patch {f}, so `git {what}` is blocked."
            for p in paths:
                rel = posixpath.join(directory, p) if directory else p
                if any(g.ctx.git_protected(key(os.path.join(base, rel))) for base in (g.top, g.cwd)):
                    hits.append(rel)
        return _blocked(what, hits + (g.local() if what == "am" else []))
    return handler


def g_clean(g, rest):
    keep: list[str] = []
    paths: list[str] = []
    dd = False
    i = 0
    while i < len(rest):
        a = rest[i]
        if dd:
            paths.append(a)
        elif a == "--":
            dd = True
        elif a in ("-e", "--exclude") and i + 1 < len(rest):
            keep += [a, rest[i + 1]]
            i += 1
        elif a.startswith("--"):
            if a not in ("--force", "--interactive", "--dry-run"):
                keep.append(a)
        elif a.startswith("-"):
            flags = "".join(ch for ch in a[1:] if ch not in "fin")
            if flags:
                keep.append("-" + flags)
        else:
            paths.append(a)
        i += 1
    names = []
    for line in g.run("clean", "-n", *keep, "--", *paths).splitlines():
        if line.startswith("Would remove "):
            rel = line[len("Would remove "):].strip()
            k = key(os.path.join(g.cwd, rel))
            if g.ctx.git_protected(k) or any(under(r, k) for r in (g.ctx.tests, g.ctx.hooks)):
                names.append(rel)
    return _blocked("clean", names)


GIT_HANDLERS = {
    "checkout": g_checkout, "switch": g_switch, "restore": g_restore, "reset": g_reset, "stash": g_stash,
    "revert": _g_pick("revert"), "cherry-pick": _g_pick("cherry-pick"), "merge": g_merge,
    "rebase": g_rebase, "pull": g_pull, "apply": _g_patch("apply"), "am": _g_patch("am"), "clean": g_clean,
}


def git_check(args, cwd, relevant, has_sub, ctx) -> str | None:
    gcwd = cwd
    i = 0
    while i < len(args):
        a = args[i]
        if a == "-C" and i + 1 < len(args):
            gcwd = ctx.to_abs(args[i + 1], gcwd)
            i += 2
            continue
        if a in ("-c", "--config-env") and i + 1 < len(args):
            kv = args[i + 1]
            if kv.split("=", 1)[0].lower().startswith(DANGEROUS_GIT_CONFIG) or "!" in kv:
                return "protect_tests: `git -c` with an alias or core setting can run any command; ask the user."
            i += 2
            continue
        if a.startswith(("--git-dir", "--work-tree", "--exec-path")):
            return "protect_tests: git with --git-dir, --work-tree or --exec-path can't be checked; ask the user."
        if a.startswith("-"):
            i += 1
            continue
        break
    sub = args[i].lower() if i < len(args) else ""
    rest = args[i + 1:]
    if any(r == "--output" or r.startswith("--output=") for r in rest):
        return "protect_tests: `git --output` writes a file and is blocked. Read the output instead."
    if sub == "config" and any(r.lower().startswith(DANGEROUS_GIT_CONFIG) for r in rest):
        return "protect_tests: setting a git alias or core option can run any command; ask the user."
    handler = GIT_HANDLERS.get(sub)
    if handler:
        if has_sub:
            return f"protect_tests: `git {sub}` with a command substitution can't be checked. Run it with plain values."
        try:
            return handler(_Git(gcwd, ctx), rest)
        except (GitError, subprocess.TimeoutExpired, OSError) as e:
            return f"protect_tests: could not check `git {sub}` ({e}), so it is blocked to be safe."
    if not sub or sub in SAFE_GIT or not relevant:
        return None
    return f"protect_tests: `git {sub}` is not allowed on committed tests, .claude/hooks or the settings. " + ADVICE


# --------------------------------------------------------------------------- main


def decide(data: dict) -> str | None:
    tool = data.get("tool_name") or ""
    ti = data.get("tool_input")
    if ti is None:
        ti = {}
    project = os.environ.get("CLAUDE_PROJECT_DIR") or data.get("cwd") or os.getcwd()
    ctx = Ctx(project, os.path.expanduser("~"))
    cwd = ctx.to_abs(data.get("cwd") or project, ctx.project)
    if tool in FILE_TOOLS:
        return check_file_tool(tool, ti, cwd, ctx)
    if tool in SHELL_TOOLS:
        return check_shell(tool, ti, cwd, ctx)
    return None


def main() -> None:
    raw = sys.stdin.buffer.read().decode("utf-8", "replace")
    try:
        reason = decide(json.loads(raw))
    except Exception as e:  # fail closed when a protected path is involved
        reason = None
        if mentions_protected(raw):
            reason = (f"protect_tests: the hook could not check this action ({type(e).__name__}: {e}), "
                      "and it mentions a protected path, so it is blocked.")
    if reason:
        sys.stdout.write(json.dumps({"hookSpecificOutput": {
            "hookEventName": "PreToolUse",
            "permissionDecision": "deny",
            "permissionDecisionReason": reason,
        }}))
    sys.exit(0)


if __name__ == "__main__":
    main()
