#!/usr/bin/env python3
"""Static contract for duplicant-anchored UI speech bubbles."""

from pathlib import Path
import sys
import traceback

from verify_restart_load_contract import body, ordered


ROOT = Path(__file__).resolve().parents[1]


def main() -> int:
    overlay = (ROOT / "mods/OniMcp/UI/ToolCallSpeechOverlay.cs").read_text(encoding="utf-8")
    game = (ROOT / "mods/OniMcp/Tools/Impl/Core/GameControlTools.cs").read_text(encoding="utf-8")
    ui = (ROOT / "mods/OniMcp/Tools/Impl/Ui/UiControlTools.cs").read_text(encoding="utf-8")
    hint = (ROOT / "mods/OniMcp/Tools/Impl/Ui/UiHintTools.cs").read_text(encoding="utf-8")
    registry = (ROOT / "mods/OniMcp/Tools/Core/OniToolRegistry.cs").read_text(encoding="utf-8")
    middleware = (ROOT / "mods/OniMcp/Tools/Core/ToolCallMiddleware.cs").read_text(encoding="utf-8")
    code_mode = (ROOT / "mods/OniMcp/Tools/Entry/CodeModeTools.cs").read_text(encoding="utf-8")

    assert "ShowNearPlayerMouse" in overlay
    assert "ShowBubble(message.Trim(), seconds, null)" in overlay
    assert "ShowNearDuplicant" in overlay
    assert "Camera.main.WorldToScreenPoint(head)" in overlay
    assert "followTarget = target != null" in overlay
    assert "Mathf.Max(0.5f, seconds)" in overlay
    assert "PositionBubbleNearTarget();" in overlay
    assert "if (bubbleTarget == null || Camera.main == null)" in overlay
    assert "bool visible = screen.z > 0f" in overlay
    assert "bubbleRoot.SetActive(visible);" in overlay

    for source in (game, ui, hint):
        assert "speech_bubble" in source
        for parameter in ('["name"]', '["id"]', '["text"]', '["duration"]'):
            assert parameter in source, f"missing {parameter} schema in aggregate layer"

    assert "ToolUtil.FindDupe(args)" in hint
    assert "ToolCallSpeechOverlay.ShowNearDuplicant(text, dupe, duration)" in hint
    assert "Mathf.Clamp(ToolUtil.GetFloat(args, \"duration\") ?? 5f, 0.5f, 30f)" in hint
    assert 'case "speech_bubble":\n                            return CreateDuplicantSpeechBubble().Handler(args);' in hint
    speech_tool = hint[hint.index("private static McpTool CreateDuplicantSpeechBubble()") :]
    assert "Hidden = true" in speech_tool
    for field in ('["created"]', '["text"]', '["duration"]', '["dupe"]'):
        assert field in hint, f"missing result field {field}"
    assert "Duplicant not found for the supplied name or id" in hint
    # Public code_mode inherits task into the same validated registry route as direct calls.
    schema = body(registry, "private static List<McpToolInfo> BuildToolInfos()")
    assert "properties[ToolCallMiddleware.TaskDescriptionParameter]" in schema
    assert "required.Add(ToolCallMiddleware.TaskDescriptionParameter)" in schema
    invoke = body(registry, "private static CallToolResult InvokeToolCore")
    ordered(invoke, "TryGetTaskDescription(arguments", "MissingTaskDescription(tool.Name",
            "PresentTaskDescription(taskDescription)", "tool.Handler(arguments")
    task = body(middleware, "public static bool TryGetTaskDescription")
    assert "token?.Type == JTokenType.String" in task
    assert "!string.IsNullOrWhiteSpace(description)" in task
    display = body(middleware, "public static void PresentTaskDescription")
    assert "ToolCallSpeechOverlay.ShowNearPlayerMouse(description)" in display
    primitive = body(code_mode, "private static string CallPrimitive")
    ordered(primitive, 'args["task"] = task', "OniToolRegistry.CallToolFromWorldEditor(tool, args, true)")

    # The operation's own schema and forwarding chain describe the speech fields.
    forward_ui = body(game, "private static CallToolResult ForwardUi")
    ordered(forward_ui, 'forwarded["domain"] = uiDomain', "UiControlTools.ControlUi().Handler(forwarded)")
    assert 'return ForwardUi(args);' in body(game, "public static McpTool ControlGame()")
    assert 'return ForwardFeedback(args, "hint");' in body(ui, "public static McpTool ControlUi()")
    forward_feedback = body(ui, "private static CallToolResult ForwardFeedback")
    ordered(forward_feedback, 'forwarded["domain"] = feedbackDomain',
            "UiHintTools.ControlUiFeedback().Handler(forwarded)")
    assert "ControlUiHint().Handler(forwarded)" in body(hint, "public static McpTool ControlUiFeedback()")

    print("duplicant speech-bubble contract passed")
    return 0


if __name__ == "__main__":
    try:
        sys.exit(main())
    except AssertionError as error:
        print(f"duplicant speech-bubble contract FAILED: {error}")
        traceback.print_exc()
        sys.exit(1)
