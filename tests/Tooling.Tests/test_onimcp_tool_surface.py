from contextlib import redirect_stderr
from io import StringIO
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "scripts"))
from onimcp_verify_factories import resolve_factory
from verify_onimcp_tool_surface import (
    EXPECTED_PUBLIC,
    EXPECTED_REGISTERED,
    assert_approval_overrides,
    assert_default_public_surface,
)


def sources(*texts):
    return {Path(f"source_{index}.cs"): text for index, text in enumerate(texts)}


class FactoryParsingTests(unittest.TestCase):
    def test_forwarded_factory_resolves_qualified_constant(self):
        source = sources(
            'internal static class Names { public const string Search = "search"; }',
            '''internal static class CodeModeTools {
                public const string SearchToolName = Names.Search;
                public static McpTool ControlSearch() { return Catalog.Create(); }
            }''',
            '''internal static class Catalog {
                internal static McpTool Create() {
                    return new McpTool { Name = CodeModeTools.SearchToolName, Hidden = false };
                }
            }''',
        )
        resolved = resolve_factory("CodeModeTools", "ControlSearch", source)
        self.assertEqual(resolved["canonical"], "search")
        self.assertFalse(resolved["hidden"])
        self.assertEqual(resolved["aliases"], [])

    def test_expression_forwarder_does_not_read_the_next_method(self):
        source = sources('''internal static class Entry {
            public static McpTool Create() => Target.Make();
            public static McpTool Unrelated() {
                return new McpTool { Name = "wrong_tool" };
            }
        }
        internal static class Target {
            public static McpTool Make() => new McpTool {
                Name = "search", Description = "braces } and semicolon ;",
                Handler = args => { return Result(); }
            };
        }''')
        self.assertEqual(resolve_factory("Entry", "Create", source)["canonical"], "search")

    def test_local_constant_and_local_expression_forwarding(self):
        source = sources('''internal static class Entry {
            private const string ToolName = "code_mode";
            public static McpTool Create() => Make();
            private static McpTool Make() => new McpTool() { Name = ToolName };
        }''')
        self.assertEqual(resolve_factory("Entry", "Create", source)["canonical"], "code_mode")

    def test_aliases_and_hidden_flags_are_preserved(self):
        source = sources('''internal static class Entry {
            public static McpTool Create() { return new McpTool {
                Name = "example", Aliases = new List<string> { "retired_alias" }, Hidden = true
            }; }
        }''')
        result = resolve_factory("Entry", "Create", source)
        self.assertEqual(result["aliases"], ["retired_alias"])
        self.assertTrue(result["hidden"])

    def test_invalid_factories_fail_instead_of_guessing(self):
        examples = (
            '''internal static class Entry {
                public static McpTool Create() => Again();
                private static McpTool Again() => Create();
            }''',
            '''internal static class Entry {
                public static McpTool Create() => new McpTool { Name = Missing.ToolName };
            }''',
            '''internal static class Entry {
                private const string First = Second;
                private const string Second = First;
                public static McpTool Create() => new McpTool { Name = First };
            }''',
            '''internal static class Entry {
                public static McpTool Create() => Unknown(1);
                public static McpTool Next() => new McpTool { Name = "wrong_tool" };
            }''',
        )
        for example in examples:
            with self.subTest(example=example), redirect_stderr(StringIO()), self.assertRaises(SystemExit):
                resolve_factory("Entry", "Create", sources(example))


class PublicSurfaceTests(unittest.TestCase):
    constants = sources('''internal static class CodeModeTools {
        public const string ToolName = "code_mode";
        public const string SearchToolName = "search";
    }''')
    initialize = '''
        if (Environment.GetEnvironmentVariable("ONIMCP_LEGACY_TOOLS") != "1") {
            foreach (var tool in _tools.Values)
                tool.Hidden = tool.Name != CodeModeTools.ToolName && tool.Name != CodeModeTools.SearchToolName;
            ToolCache.Clear();
        }
        _cachedToolInfos = BuildToolInfos();
    '''

    def test_default_public_surface_is_derived_from_registry(self):
        self.assertEqual(
            assert_default_public_surface(self.initialize, self.constants, EXPECTED_REGISTERED),
            EXPECTED_PUBLIC,
        )
        self.assertEqual(len(EXPECTED_REGISTERED), 10)
        self.assertEqual(EXPECTED_PUBLIC, {"search", "code_mode"})

    def test_visibility_regressions_are_rejected(self):
        for invalid in (
            self.initialize.replace('!= "1"', '== "1"'),
            self.initialize.replace(" && tool.Name != CodeModeTools.SearchToolName", ""),
            self.initialize.replace(" && ", " || "),
            self.initialize.replace("_tools.Values", "_internalOperations.Values"),
            self.initialize.replace("ToolCache.Clear();", ""),
            self.initialize.replace("_cachedToolInfos = BuildToolInfos();", ""),
        ):
            with self.subTest(invalid=invalid), redirect_stderr(StringIO()), self.assertRaises(SystemExit):
                assert_default_public_surface(invalid, self.constants, EXPECTED_REGISTERED)

    def test_approval_overrides_can_be_a_registered_subset(self):
        config = '''[mcp_servers.oni]
url = "http://localhost:8788/mcp/"
[mcp_servers.oni.tools.world_editor]
approval_mode = "approve"
[mcp_servers.oni.tools.agent_control]
approval_mode = "approve"
'''
        assert_approval_overrides(config, EXPECTED_REGISTERED)

    def test_unknown_duplicate_or_changed_approval_overrides_are_rejected(self):
        section = '[mcp_servers.oni.tools.world_editor]\napproval_mode = "approve"\n'
        for invalid in (
            section.replace("world_editor", "read_control"),
            section + section,
            section.replace('"approve"', '"never"'),
            section.replace('approval_mode = "approve"', ""),
        ):
            with self.subTest(invalid=invalid), redirect_stderr(StringIO()), self.assertRaises(SystemExit):
                assert_approval_overrides(invalid, EXPECTED_REGISTERED)


if __name__ == "__main__":
    unittest.main()
