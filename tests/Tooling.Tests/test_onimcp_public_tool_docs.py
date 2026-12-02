from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "scripts"))
from verify_onimcp_public_tool_docs import (
    assert_exact_public,
    assert_no_direct_internal_guidance,
    extract_public_tool_table,
)


class PublicToolDocumentationTests(unittest.TestCase):
    table = "| Tool | Purpose |\n| --- | --- |\n| `search` | Discover |\n| `code_mode` | Execute |\n"

    def test_default_public_surface_has_two_tools(self):
        assert_exact_public(extract_public_tool_table(self.table, "fixture"), "fixture")

    def test_single_tool_and_hidden_controls_are_not_default_public(self):
        for names in ({"code_mode"}, {"search", "code_mode", "world_editor"},
                      {"agent_control", "benchmark", "building_control", "game_control",
                       "navigation_control", "orders_control", "server_control", "world_editor"}):
            with self.subTest(names=names), self.assertRaises(SystemExit):
                assert_exact_public(names, "fixture")

    def test_duplicate_and_malformed_identifiers_are_rejected(self):
        for table in (self.table + "| `search` | Duplicate |\n",
                      self.table + "| **world_editor** | Bad identifier |\n"):
            with self.subTest(table=table), self.assertRaises(SystemExit):
                extract_public_tool_table(table, "fixture")

    def test_code_fences_are_not_public_tables(self):
        wrapped = "```markdown\n" + self.table + "```\n\n" + self.table
        self.assertEqual(extract_public_tool_table(wrapped, "fixture"), {"search", "code_mode"})

    def test_direct_hidden_examples_are_rejected(self):
        for text in (
            "Use `world_editor` to inspect the map.",
            "`read_control domain=world action=search`",
            '```json\n{"method":"tools/call","params":{"name":"game_control"}}\n```',
        ):
            with self.subTest(text=text), self.assertRaises(SystemExit):
                assert_no_direct_internal_guidance(text)

    def test_indented_json_examples_keep_admission_checks(self):
        assert_no_direct_internal_guidance(
            '1. Result:\n   ```json\n   {"status":"submitted"}\n   ```\n'
        )
        with self.assertRaises(SystemExit):
            assert_no_direct_internal_guidance(
                '1. Call:\n   ```json\n   {"method":"tools/call",'
                '"params":{"name":"world_editor"}}\n   ```\n'
            )

    def test_code_mode_operations_remain_valid_guidance(self):
        assert_no_direct_internal_guidance(
            'Use `code_mode` and `oni.call("world_editor", {command: "read"})`.\n'
            '```json\n{"method":"tools/call","params":{"name":"code_mode",'
            '"arguments":{"task":"Read state","code":"return oni.tools();"}}}\n```'
        )


if __name__ == "__main__":
    unittest.main()
