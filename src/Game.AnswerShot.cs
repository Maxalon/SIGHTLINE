using System;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// Harness hook (screenshot only). SIGHTLINE_ANSWERSHOT=<what>[:<frames>], with SIGHTLINE_ANSWER=<kind>: the answer
    /// pod stood in front of the squad on open ground, `frames` before the picture. what = board, or use (its rule
    /// at work), aim (its unit under the cursor), loud.
    public void DebugAnswerShot(string what)
    {
        SquadConcealed = false; BriefLines = null; BannerTimer = 0;
        var pod = Enemies.Where(e => e.Answer != AnswerKind.None && e.Alive).ToList(); if (pod.Count == 0) { Console.WriteLine("ANSWERSHOT: no pod"); return; }
        var kind = pod[0].Answer; var squad = Players.Where(p => p.Alive && !p.IsVip).ToList();
        (int x, int y) at = (4, 4); int best = -1;
        for (int x = 4; x < Grid.W - 10; x++) for (int y = 4; y < Grid.H - 5; y++)
        {
            int open = 0; for (int dx = 0; dx < 9; dx++) for (int dy = -2; dy <= 2; dy++) if (Grid.IsFloor(x + dx, y + dy) && Grid.CanSee(x, y, x + dx, y + dy)) open++;
            if (open > best) { best = open; at = (x, y); }
        }
        void Move(Unit m, int x, int y)
        {
            for (int r = 0; r < 4; r++) for (int dx = -r; dx <= r; dx++) for (int dy = -r; dy <= r; dy++)
                if (Grid.InBounds(x + dx, y + dy) && Grid.IsFloor(x + dx, y + dy) && (UnitAt(x + dx, y + dy) is null || UnitAt(x + dx, y + dy) == m)) { (m.X, m.Y) = (x + dx, y + dy); m.SyncPos(); return; }
        }
        foreach (var e in Enemies.Where(e => !pod.Contains(e))) if (Util.ChebyDist(e.X, e.Y, at.x, at.y) < 14) Move(e, Grid.W - 3, 2);
        var u = squad[0]; int k = 0;
        Move(u, at.x, at.y); foreach (var m in squad.Skip(1)) Move(m, at.x - 1, at.y + (kind == AnswerKind.Pack ? 5 : 1) + k++ % 2);
        var lead = pod.Find(e => e.Cls is "SHIELD" or "MEDIC" or "SNIPER" or "SPOTTER") ?? pod[0];
        Move(lead, at.x + (kind is AnswerKind.Wall or AnswerKind.Pack ? 4 : 7), at.y); k = 0;
        foreach (var e in pod.Where(e => e != lead)) Move(e, at.x + (kind == AnswerKind.Pack ? 4 : 5) + k % 2, at.y - 1 + 2 * (k++ % 2));
        foreach (var e in pod) { e.Alert = AlertLevel.Alert; if (e.HasShieldArc) (e.ShieldDx, e.ShieldDy) = (-1, 0); }
        Selected = u; u.ActionsLeft = 2; Vision.Refresh(Grid, Players); RefreshContacts(); RecomputeMoveCost(); View3D.FrameOnSquad(Grid, squad.Concat(pod).ToList()); View3D.Zoom = 1.5f;
        var other = pod.Find(e => e != lead) ?? lead;
        EnemyObserve(); if (kind == AnswerKind.Nest) TakeLock(lead);
        if (what == "aim") { KbCursor = true; CurX = HoverX = other.X; CurY = HoverY = other.Y; HoverValid = true; return; }
        if (what == "meet") { _answersMet.Clear(); MeetAnswer(); return; }
        if (what == "loud") { _loudSaid = -1; SayLoud(u); return; }
        if (what != "use") return;
        ShotResult Sure(Unit a, Unit d, int dmg) { ShotResult r; int n = 0; do r = Combat.Resolve(Grid, a, d, 100); while (!r.Hit && n++ < 300); r.Damage = dmg; return r; }
        switch (kind)
        {
            case AnswerKind.Aid: other.Hp = 2; Enqueue(new ShotAnim(u, other, Sure(u, other, 5)), Team.Player); break;
            case AnswerKind.Pack: Enqueue(new ShotAnim(other, u, Sure(other, u, 1)), Team.Enemy); break;
            case AnswerKind.Nest: Enqueue(new ShotAnim(lead, u, Sure(lead, u, 3)), Team.Enemy); break;
            case AnswerKind.Battery: if (pod.Find(e => e.HasSiege) is { } gun) { gun.ChargeX = u.X; gun.ChargeY = u.Y; gun.ChargeTurns = SiegeFuse; ShowBanner("ARTILLERY INCOMING", true); } break;
        }
    }

    /// SIGHTLINE_ANSWERSHOT=map: the war map before a node that holds two kinds; SIGHTLINE_MOUSEPARK puts the cursor on it.
    public void DebugAnswerMap()
    {
        var from = _run.Map.Where(n => n.Next.Any(i => _run.Map.First(m => m.Id == i).Answers.Length > 1)).OrderBy(n => n.Mission).First();
        _run.MapPos = from.Id; _run.Mission = from.Mission; _run.CurrentCard = from.Card;
        _run.DebriefSurvivors(); _run.PendingPerks.Clear(); _run.PendingSpecs.Clear(); _run.BoonOffer.Clear(); _shopDone = true; Phase = Phase.Barracks;
    }
}
