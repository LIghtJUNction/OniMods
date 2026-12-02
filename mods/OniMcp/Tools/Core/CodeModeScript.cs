using System;

namespace OniMcp.Tools
{
    internal static class CodeModeScript
    {
        internal const string Prelude = @"
const print = (...a) => __print(a.map((x) => typeof x === 'string' ? x : (x === undefined ? 'undefined' : JSON.stringify(x))).join(' '));
const oni = (() => {
  const unwrap = (r) => {
    if (r.isError) throw new Error(r.text);
    const t = r.text;
    if (typeof t === 'string' && (t[0] === '{' || t[0] === '[')) { try { return JSON.parse(t); } catch (e) {} }
    return t;
  };
  const call = (tool, args) => unwrap(JSON.parse(__call(tool, JSON.stringify(args || {}))));
  const norm = (u) => typeof u === 'string' ? { condition: u } : { until: u };
  const game = (action, extra) => call('game_control', Object.assign({ domain: 'speed', action }, extra || {}));
  const we = (command, extra) => call('world_editor', Object.assign({ command }, extra || {}));
  const agent = (action, args) => call('agent_control', Object.assign({ action }, args || {}));
  const area = (action) => (x1, y1, x2, y2, o) => agent(action, Object.assign({ x1, y1, x2, y2, confirm: true }, o || {}));
  const api = {
    call, agent,
    tools: (q, opts) => {
      const args = Object.assign({}, opts || {});
      if (q !== undefined) args.query = q;
      return unwrap(JSON.parse(__tools(JSON.stringify(args))));
    },
    read: (path, o) => we('read', Object.assign({ path }, o || {})),
    ls: (path, o) => we('ls', Object.assign({ path: path || '/' }, o || {})),
    grep: (pattern, path, o) => we('grep', Object.assign({ pattern, path: path || '/active' }, o || {})),
    search: (query, o) => we('search', Object.assign({ query }, o || {})),
    edit: (path, content, o) => we('edit', Object.assign({ path, content, confirm: true }, o || {})),
    pause: () => game('pause'),
    resume: (speed) => speed ? game('set_speed', { speed }) : game('resume'),
    time: () => game('time'),
    waitFor: (until, o) => game('step_until', Object.assign(norm(until), { wait: true, speed: 3 }, o || {})),
    sleep: (sec) => game('step_until', { until: { fact: 'never' }, maxGameSeconds: Math.max(1, Math.min(600, sec)), wait: true, speed: 3 }),
    element: (name) => JSON.parse(__element(name)),
    events: {
      seq: () => __seq(),
      since: (seq, types, limit) => JSON.parse(__events(seq || 0, JSON.stringify([].concat(types || [])), limit || 50))
    },
    waitEvent: (types, opts) => {
      const o = Object.assign({ run: true, speed: 3, maxGameSeconds: 120, maxWallSeconds: 60 }, opts || {});
      const from = o.fromSeq !== undefined ? o.fromSeq : __seq();
      return JSON.parse(__wait(JSON.stringify([].concat(types || '*')), from,
        o.maxGameSeconds, o.maxWallSeconds, !!o.run, o.speed));
    },
    calc: {
      cycleSeconds: 600,
      cToK: (c) => c + 273.15,
      kToC: (k) => k - 273.15,
      heatKDTU: (massKg, shc, dK) => massKg * shc * dK,
      perCycle: (v) => v * 600,
      perSecond: (v) => v / 600,
      clamp: (v, lo, hi) => Math.max(lo, Math.min(hi, v))
    },
    dashboard: () => agent('dashboard'),
    map: (x1, y1, x2, y2) => agent('map', { x1, y1, x2, y2 }),
    ports: (x, y, prefabId) => agent('ports', { x, y, prefabId }),
    dig: area('dig'), mop: area('mop'), sweep: area('sweep'), harvest: area('harvest'), cancel: area('cancel'),
    build: (prefabId, x, y, o) => agent('build', Object.assign({ prefabId, x, y, confirm: true }, o || {})),
    wire: (points, o) => agent('wire', Object.assign({ points, confirm: true }, o || {})),
    deconstruct: (x, y, type) => agent('deconstruct', { x, y, type, confirm: true }),
    enable: (x, y, enabled) => agent('enable', { x, y, enabled, confirm: true }),
    priority: (x, y, priority) => agent('priority', { x, y, priority, confirm: true }),
    research: (id) => agent('research', { id, confirm: !!id }),
    moveDupe: (name, x, y) => agent('move_dupe', { name, x, y, confirm: true }),
    pod: { list: () => agent('pod_list'), claim: (o) => agent('pod_claim', Object.assign({ confirm: true }, o || {})) },
    until: async (predicate, opts) => {
      const o = Object.assign({ everyGameSeconds: 5, maxGameSeconds: 120, stopOn: 'danger' }, opts || {});
      let spent = 0;
      while (true) {
        if (await predicate()) return { ok: true, spentGameSeconds: spent };
        if (spent >= o.maxGameSeconds) return { ok: false, reason: 'timeout', spentGameSeconds: spent };
        const step = Math.min(o.everyGameSeconds, o.maxGameSeconds - spent);
        const r = api.waitFor(o.stopOn || { fact: 'never' }, { maxGameSeconds: step });
        const elapsed = r && r.elapsedGameSeconds;
        if (typeof elapsed === 'number' && Number.isFinite(elapsed) && elapsed > 0) spent += elapsed;
        if (r && r.stopReason && r.stopReason !== 'timeout_game_time')
          return { ok: false, reason: r.stopReason, spentGameSeconds: spent };
        if (!(typeof elapsed === 'number' && Number.isFinite(elapsed) && elapsed > 0))
          return { ok: false, reason: 'no_game_time_progress', spentGameSeconds: spent };
      }
    }
  };
  return api;
})();
";

        // Cleanup runs inside the host call, before Jint can interrupt the next statement.
        internal static T WaitEvent<T>(bool run, System.Action resume, Func<T> wait, System.Action pause)
        {
            if (!run)
                return wait();

            try
            {
                resume();
                return wait();
            }
            finally
            {
                pause();
            }
        }
    }
}
