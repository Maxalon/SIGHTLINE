using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// ══════════════════ FROM WHERE THEY COME ══════════════════
    /// What a banner has said about hostiles on their way, for the picture: the edge of the board, or in a tower the floor. Never more than
    /// the words said: every tile of that edge alike, free or not, and of a floor only which. Until the end of that turn.
    int _whenceUntil = -1; readonly List<(int x, int y, int dx, int dy)> _whenceRim = new(); readonly List<int> _whenceFloors = new();

    void SayWhence(int until, IEnumerable<int> floors, Func<int, int, bool> edge)
    {
        _whenceUntil = until; _whenceRim.Clear(); _whenceFloors.Clear(); _whenceFloors.AddRange(floors);
        if (Atlas.Tall) return;
        for (int x = 0; x < Grid.W; x++) for (int y = 0; y < Grid.H; y++)
        {
            int dx = x == 0 ? 1 : x == Grid.W - 1 ? -1 : 0, dy = y == 0 ? 1 : y == Grid.H - 1 ? -1 : 0;
            if ((dx == 0) != (dy == 0) && (x + y) % 2 == 0 && edge(x, y)) _whenceRim.Add((x, y, dx, dy));
        }
    }
    void ForgetWhence() { _whenceUntil = -1; _whenceRim.Clear(); _whenceFloors.Clear(); }
    bool WhenceOn => Phase == Phase.PlayerTurn && _turnCount <= _whenceUntil;
    /// Edge tiles they come over, with the way in.
    public IReadOnlyList<(int x, int y, int dx, int dy)> WhenceRim => WhenceOn ? _whenceRim : Array.Empty<(int, int, int, int)>();
    /// Floors of the tower they come onto.
    public IReadOnlyList<int> WhenceFloors => WhenceOn && Atlas.Tall ? _whenceFloors : Array.Empty<int>();
}
