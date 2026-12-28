using System;
using System.Linq;

namespace Sightline;

// THE LAST ONES COME TOGETHER. With a handful of hostiles on the board the squad met them two at a time and shot each pair in its own turn:
// one mission in five passed without a hostile getting off more than one shot. So once the squad is known and no more than RallyAt hostiles stand,
// whoever still sleeps is told where, and comes. They know what the one who calls knows: a soldier it sees or saw, or where the shot was. Nobody is added.
// Not in a tower: few missions there are empty, and who comes down when is settled in Game.LastLook.cs.
// SIGHTLINE_RALLY=0; at,from prices it.
public partial class Game
{
    public static int RallyAt = 5, RallyFrom = 3;

    /// The hostiles' turn begins.
    void Rally()
    {
        if (RallyAt <= 0 || !AiFog || Mode != GameMode.Campaign || Atlas.Tall || SquadConcealed || _run.Mission < RallyFrom || _run.Mission >= Run.MaxMissions || Enemies.Count(e => e.Alive) > RallyAt) return;
        var idle = Enemies.Where(e => e.Alive && !e.Active && e.PodId >= 0).ToList();
        if (idle.Count == 0) return;
        var told = Enemies.Where(e => e.Alive && e.Active).Select(e => Mind(e.PodId)).OrderByDescending(m => m.Contact).FirstOrDefault(m => m.Seen.Count > 0);
        var where = told != null ? told.Seen.Where(s => !s.Key.Downed).Select(s => (who: s.Key, x: s.Value.ghost.X, y: s.Value.ghost.Y)).ToList() : new();
        if (where.Count == 0 && _loud.by is { Alive: true } by && _loud.turn == _turnCount && !_loud.quiet) where.Add((by, _loud.x, _loud.y));
        if (where.Count == 0) return;
        foreach (int pod in idle.Select(e => e.PodId).Distinct()) foreach (var (who, x, y) in where) Learn(pod, who, x, y);
        foreach (var e in idle) e.Alert = AlertLevel.Alert;
        AiTele.Add("rally");
        _rallied = true;
    }
    bool _rallied;
    /// As the squad's turn begins: that they come, not from where.
    void SayRally()
    {
        if (!_rallied) return;
        _rallied = false; ShowBanner("THE REST ARE COMING", true, Audio.CueFor(Audio.GameEvent.Contact)); BannerSub = "the last hostiles were told where you were";
        Stats.Log(_turnCount, (int)Team.Enemy, "The last hostiles are coming");
    }
}
