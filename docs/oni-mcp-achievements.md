# Achievement control

OniMcp exposes colony and Steam achievement inspection through the `achievements` domain of `game_control`. The public MCP surface remains `search` and `code_mode`.

Achievement changes are disabled by default: `OniMcpOptions.EnableCheats` is `false`. A player who explicitly wants achievement cheats must enable that local PLib/configuration option first. Request arguments, payload fields, and `confirm: true` cannot enable it. The router and achievement handler both enforce the gate. See [CheatAccessPolicy](../mods/OniMcp/Tools/Impl/Core/CheatAccessPolicy.cs).

| Action | Behavior with cheats disabled | Additional requirements when enabled |
| --- | --- | --- |
| `status` | Reads platform totals, missing IDs, read failures, colony progress, eligibility flags, and stats-operation receipts. | An initialized ONI Steam session. |
| `refresh` | Requests Steam stats asynchronously; does not unlock achievements. | The existing Steam account must be online; poll `status` for completion. |
| `unlock_all` | Rejected. | Loaded and paused colony, `confirm: true`, and explicit player authorization. |
| `victory` | Rejected. | Paused colony, `confirm: true`, and completed Thriving colony achievement. |

Inspect the running schema and current state first:

```javascript
print(oni.tools('game_control'));
print(oni.call('game_control', {domain: 'achievements', action: 'status'}));
```

After the player has authorized cheats and enabled the local setting:

```javascript
oni.pause();
print(oni.call('game_control', {
  domain: 'achievements', action: 'unlock_all', confirm: true
}));
```

The operation preserves already unlocked achievements, submits missing platform achievements in one `StoreStats` batch, and returns per-item write failures. It does not save the colony, change sandbox/debug eligibility flags, or modify world resources. Colony and platform progress are separate; a platform write failure does not undo earlier colony changes.

An accepted stats request is initially pending. Inspect its operation number, request/completion timestamps, and callback result, then request a refresh and recheck all counts. `k_EResultOK` is an upload callback result, not evidence that the colony was saved. Zero catalog entries, missing IDs, read failures, or pending callbacks must not be reported as completion. Steam's full catalog and the current colony's applicable achievement set are reported separately.

`nativeVictorySequenceStartedUtc` records a native ending request. `videoScreenActive` observes the game's video screen. Neither alone proves that the full ending played; inspect the actual ending before making that claim. Durable colony progress likewise requires a separately authorized save/reload check.

Implementation: [AchievementControlTools](../mods/OniMcp/Tools/Impl/Core/AchievementControlTools.cs). Steam API semantics are described in the [ISteamUserStats reference](https://partner.steamgames.com/doc/api/ISteamUserStats).

Host tests cover access decisions and public routing. A reference build checks API compatibility. They do not validate live Steam callbacks, Unity ending playback, or save persistence. This maintenance pass does not launch the game, so those runtime checks remain separate.
