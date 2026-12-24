"""The messages of TubeKit for Unity's level checks, read from its code, for the test that holds
docs\\weenies\\level-checks.md to them word for word.

    python tests\\docs\\level_messages.py            each message as the page writes it, with the file and line
    python tests\\docs\\level_messages.py --missing  the messages the page lacks, and the page's lines no message has

A message is the first argument of a call Error(, Warning(, Warn(, or Note(, of add(IssueLevel.<kind>, ...), or of
notes.Add( or warnings.Add(, or the message of ItemExporter.VersionWarning(,
in unity\\com.retubed.tubekit\\Editor\\Levels.
Its literal text is kept, and every part the code fills in (a name, a number, a choice of words) becomes "...", as
the page writes it. Two parts filled in side by side make one "...".
"""
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
LEVELS = os.path.join(ROOT, "unity", "com.retubed.tubekit", "Editor", "Levels")
PAGE = os.path.join(ROOT, "docs", "weenies", "level-checks.md")
CALL = re.compile(r"(?<![\w.])(?:(?:e|this|issues|none)\.)?(Error|Warning|Warn|Note)\(|\badd\(IssueLevel\.(Error|Warning|Note),\s*|\b(?:look\.)?([Nn]otes|[Ww]arnings|[Ee]rrors)\.Add\(|\bItemExporter\.(VersionWarning)\(\w+,\s*\w+,\s*[\w.]+,\s*")
DEFINITION = re.compile(r"(?:Issue|void|IssueList)\s+$")
FILL = "..."
# methods outside the Levels folder whose messages are level checks too: (file under Editor, method)
EXTRA = (("Materials/MaterialBridge.cs", "ParticleProblems"),)


def _close(src, i):
    """the index just past the parenthesis that closes the one before src[i]"""
    depth, j, quote = 1, i, None
    while j < len(src) and depth:
        c = src[j]
        if quote:
            if c == "\\" and quote != "@":
                j += 1
            elif c == '"':
                if quote == "@" and src[j + 1:j + 2] == '"':
                    j += 1
                else:
                    quote = None
        elif c == '"':
            quote = "@" if src[j - 1:j] == "@" or src[j - 2:j] == "$@" or src[j - 2:j] == "@$" else '"'
        elif c == "(":
            depth += 1
        elif c == ")":
            depth -= 1
        j += 1
    return j


def _split(expr, sep):
    """expr split at sep where it stands outside strings and brackets"""
    parts, depth, quote, start, j = [], 0, None, 0, 0
    while j < len(expr):
        c = expr[j]
        if quote:
            if c == "\\" and quote != "@":
                j += 1
            elif c == '"':
                quote = None
        elif c == '"':
            quote = "@" if expr[j - 1:j] == "@" else '"'
        elif c in "([{":
            depth += 1
        elif c in ")]}":
            depth -= 1
        elif depth == 0 and expr.startswith(sep, j):
            parts.append(expr[start:j])
            start = j + len(sep)
            j += len(sep) - 1
        j += 1
    parts.append(expr[start:])
    return parts


def _literal(op):
    """the text of a string literal operand, with an interpolation's holes as FILL, or None"""
    op = op.strip()
    if op.startswith('$"') and op.endswith('"') and len(op) > 2:
        # an interpolation: each hole, whatever quotes it holds, is filled in
        text, depth, j, inner = "", 0, 0, op[2:-1]
        while j < len(inner):
            c = inner[j]
            if depth == 0 and inner.startswith("{{", j):
                text, j = text + "{", j + 2
                continue
            if c == "{":
                if depth == 0:
                    text += FILL
                depth += 1
            elif c == "}" and depth:
                depth -= 1
            elif depth == 0:
                if c == "\\" and j + 1 < len(inner):
                    j += 1
                    c = {"n": " "}.get(inner[j], inner[j])
                text += c
            j += 1
        return text.replace("}}", "}")
    m = re.fullmatch(r'(\$?@?|@\$)"((?:[^"\\]|\\.|"")*)"', op, re.S)
    if not m:
        return None
    text = m.group(2)
    if "@" not in m.group(1):
        text = text.replace('\\"', '"').replace("\\\\", "\\").replace("\\n", " ")
    if "$" in m.group(1):
        text = re.sub(r"\{\{", "\0", text)
        text = re.sub(r"\{[^{}]*\}", FILL, text)
        text = text.replace("\0", "{").replace("}}", "}")
    return text


def _top(expr, ch):
    """the index of the first ch outside strings and brackets, or -1. A ? of ?. or ?? does not count"""
    depth, quote, j = 0, None, 0
    while j < len(expr):
        c = expr[j]
        if quote:
            if c == "\\" and quote != "@":
                j += 1
            elif c == '"':
                quote = None
        elif c == '"':
            quote = "@" if expr[j - 1:j] == "@" else '"'
        elif c in "([{":
            depth += 1
        elif c in ")]}":
            depth -= 1
        elif depth == 0 and c == ch:
            if ch != "?" or (expr[j + 1:j + 2] not in (".", "?") and expr[j - 1:j] != "?"):
                return j
        j += 1
    return -1


def _choices(expr):
    """the texts an expression can make: a ternary's branches each, anything else as one"""
    expr = expr.strip()
    while expr.startswith("(") and _close(expr, 1) == len(expr):
        expr = expr[1:-1].strip()
    q = _top(expr, "?")
    if q >= 0:
        rest = expr[q + 1:]
        c = _top(rest, ":")
        if c >= 0:
            return _choices(rest[:c]) + _choices(rest[c + 1:])
    out = [""]
    for op in _split(expr, "+"):
        t = _literal(op)
        if t is not None:
            alts = [t]
        else:
            inner = op.strip()
            alts = _choices(inner) if inner.startswith("(") and _close(inner, 1) == len(inner) else [FILL]
        out = [a + b for a in out for b in alts][:16]
    return out


def _tidy(text):
    text = re.sub(r"(?:\.\.\.\s*){2,}", FILL + " ", text)
    text = re.sub(r"\.\.\.\s+([.,:;)])", FILL + r"\1", text).strip()
    return re.sub(r"\s+", " ", text)


def templates(expr):
    """the messages an argument makes, with FILL for what the code fills in: one for each choice of words"""
    first = _split(expr, ",")[0]
    out = []
    for t in _choices(first):
        t = _tidy(t)
        if len(re.sub(r"\.\.\.|[^A-Za-z]", "", t)) >= 8 and t.count(" ") >= 2 and t not in out:
            out.append(t)
    return out


def template(expr):
    """the first message an argument makes, or None"""
    t = templates(expr)
    return t[0] if t else None


def messages(folder=LEVELS):
    """[(file relative to the repository, line, kind, [message, one for each choice of words])], one per call, in the
    files' order"""
    found = []
    for d, _, names in sorted(os.walk(folder)):
        for n in sorted(names):
            if not n.endswith(".cs"):
                continue
            path = os.path.join(d, n)
            src = open(path, encoding="utf-8").read()
            found += _calls(path, src)
    if folder == LEVELS:
        for rel, method in EXTRA:
            path = os.path.join(os.path.dirname(LEVELS), *rel.split("/"))
            src = open(path, encoding="utf-8").read()
            start = src.index(" " + method + "(")
            end = src.index("\n        }\n", start)
            found += [c for c in _calls(path, src) if start <= _offset(src, c[1]) <= end]
    return found


def _offset(src, line):
    return sum(len(x) + 1 for x in src.split("\n")[:line - 1])


def _calls(path, src):
    """[(file, line, kind, [message])] of the message calls in one file's source"""
    found = []
    for m in CALL.finditer(src):
        if DEFINITION.search(src[max(0, m.start() - 30):m.start()]):
            continue
        end = _close(src, m.end())
        word = m.group(1) or m.group(2) or ("Warning" if m.group(4) else {"n": "Note", "w": "Warning", "e": "Error"}[m.group(3)[0].lower()])
        kind = {"Warn": "Warning"}.get(word, word)
        ts = templates(src[m.end():end - 1])
        if ts:
            found.append((os.path.relpath(path, ROOT), src.count("\n", 0, m.start()) + 1, kind, ts))
    return found


def page_messages(text=None):
    """[(section, message)] the page's tables quote: the code spans of each row's first cell"""
    text = text if text is not None else open(PAGE, encoding="utf-8").read()
    out, section = [], None
    for line in text.splitlines():
        if line.startswith("## "):
            section = line[3:].strip()
        if line.startswith("| `"):
            cell = line[1:].split(" | ")[0]
        elif line.startswith("- `"):
            cell = line[2:].split("` ")[0] + "`"
        else:
            continue
        out += [(section, norm(q)) for q in re.findall(r"`([^`]+)`", cell)]
    return out


def norm(s):
    return re.sub(r"\s+", " ", s).strip()


def missing(text=None):
    """(the code's calls none of whose messages the page has, as their first message; the page's messages no call
    gives; the page's messages written twice)"""
    calls = messages()
    quoted = [q for _, q in page_messages(text)]
    have = set(quoted)
    # a message of TubeKit for Unity outside the level checks may be quoted too, such as the build's about levels
    every = {norm(t) for c in messages(os.path.dirname(LEVELS)) for t in c[3]}
    lacks = []
    for f, line, kind, ts in calls:
        if not any(norm(t) in have for t in ts):
            lacks.append(f"{f}:{line} {kind}: {ts[0]}")
    extra = sorted(q for q in have if q not in every)
    twice = sorted({q for q in quoted if quoted.count(q) > 1})
    return lacks, extra, twice


if __name__ == "__main__":
    if "--missing" in sys.argv:
        lacks, extra, twice = missing()
        for m in lacks:
            print("not on the page:", m)
        for m in extra:
            print("on the page, not in the code:", m)
        for m in twice:
            print("twice on the page:", m)
        print(f"{len(lacks)} not on the page, {len(extra)} not in the code, {len(twice)} twice")
    else:
        for f, line, kind, ts in messages():
            for t in ts:
                print(f"{f}:{line} {kind}: {t}")
