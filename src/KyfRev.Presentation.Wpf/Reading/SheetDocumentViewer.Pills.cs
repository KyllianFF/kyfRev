using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using KyfRev.DesignSystem;
using KyfRev.DesignSystem.Controls;
using KyfRev.Presentation.Wpf.Pages;

namespace KyfRev.Presentation.Wpf.Reading;

/// <remarks>
/// Les pilules des trous (rangée 43A). La couche <see cref="HolePills"/> est posée sur la zone qui défile, sous les écarts
/// entre les feuilles. La place de chaque pilule se mesure une fois, dans le repère du document ; un défilement ne fait que
/// la décaler. Elle se remesure quand les trous changent ou quand le texte se range autrement (largeur, zoom, pages).
/// </remarks>
internal sealed partial class SheetDocumentViewer
{
    /// <summary>La part de la hauteur de ligne laissée libre au-dessus et au-dessous d'une pilule.</summary>
    private const double PillInset = 0.1;

    /// <summary>De combien une pilule déborde du texte caché, de chaque côté.</summary>
    private const double PillSide = 1;

    /// <summary>Le nombre de mises en page attendues, au plus, pour qu'un trou pas encore rangé ait sa place.</summary>
    private const int PillRetries = 20;

    private Grid? _layers;
    private List<HolePill>? _pillsInDocument;
    private (int Holes, double ExtentHeight, double ExtentWidth, double ViewportWidth, string? Field) _pillsKey;
    private int _holesVersion;
    private int _pillRetries;
    private bool _awaitsPills;
    private string? _pointedHole;
    private int _leavingPills;

    /// <summary>Les trous en pilules, par-dessus le texte.</summary>
    internal HolePillsLayer HolePills { get; } = new();

    /// <summary>Des pilules sont en train de s'effacer (pour les essais).</summary>
    internal bool ArePillsLeaving => _leavingPills > 0;

    /// <summary>Les trous ont changé : leurs places se remesurent.</summary>
    private void ForgetPills()
    {
        _holesVersion++;
        _pillRetries = 0;
    }

    /// <summary>La souris vise un trou, ou plus aucun.</summary>
    private void PointAtHole(TextHole? hole)
    {
        if (hole?.Key != _pointedHole)
        {
            _pointedHole = hole?.Key;
            UpdatePills();
        }
    }

    /// <summary>
    /// Les pilules des trous affichés à l'instant s'effacent en fondu (durée « rapide »), sur une couche à part : le texte
    /// est déjà dessous, à sa place. Animations des vues réduites ou coupées : rien, il est là d'un coup.
    /// </summary>
    private void FadePills(IReadOnlyList<HolePill> gone)
    {
        if (gone.Count == 0 || _layers is not { } layers || !HolePills.IsDescendantOf(this))
        {
            return;
        }
        var leaving = new HolePillsLayer();
        leaving.Show(gone, null, null);
        layers.Children.Insert(layers.Children.IndexOf(HolePills) + 1, leaving);
        _leavingPills++;
        Transitions.Exit(
            leaving,
            () =>
            {
                _leavingPills--;
                layers.Children.Remove(leaving);
            },
            DesignKeys.FastDuration,
            kind: MotionKinds.Views);
    }

    /// <summary>Pose les pilules des trous encore masqués, là où le texte est en ce moment.</summary>
    private void UpdatePills()
    {
        if (_built is not { } built || _scroller is not { } scroller || Holes is not { IsActive: true } holes || !HolePills.IsDescendantOf(this))
        {
            _pillsInDocument = null;
            HolePills.Show([], null, null);
            return;
        }
        var scope = scroller.Content as UIElement ?? scroller;
        if (!scope.IsDescendantOf(this))
        {
            return;
        }
        var hidden = holes.Hidden;
        var key = (_holesVersion, scroller.ExtentHeight, scroller.ExtentWidth, scroller.ViewportWidth, AnsweredHole?.Key);
        if (_pillsInDocument is null || key != _pillsKey)
        {
            var complete = true;
            var measured = new List<HolePill>();
            foreach (var hole in hidden)
            {
                // Le trou où l'on tape a son champ à sa place.
                if (hole.Key == AnsweredHole?.Key)
                {
                    continue;
                }
                var runs = built.Layer.RunsBetween(hole.Start, hole.End);
                var before = measured.Count;
                AddPills(measured, hole, runs, scroller);
                complete &= runs.Count == 0 || measured.Count > before;
            }
            _pillsInDocument = measured;
            _pillsKey = key;
            if (!complete && _pillRetries++ < PillRetries)
            {
                // Un trou n'est pas encore rangé dans le texte : sa place se saura à la mise en page suivante.
                _pillsInDocument = null;
                AwaitPills();
            }
        }
        var origin = scope.TranslatePoint(default, HolePills);
        var shift = new Vector(origin.X - scroller.HorizontalOffset, origin.Y - scroller.VerticalOffset);
        var pills = new List<HolePill>((_pillsInDocument ?? []).Count);
        foreach (var pill in _pillsInDocument ?? [])
        {
            pills.Add(pill with { Place = Rect.Offset(pill.Place, shift) });
        }
        var next = AskedHole?.Key ?? (hidden.Count > 0 ? hidden[0].Key : null);
        HolePills.Show(pills, next, _pointedHole);
    }

    private void AwaitPills()
    {
        if (!_awaitsPills)
        {
            _awaitsPills = true;
            LayoutUpdated += OnPillsLaidOut;
        }
    }

    private void OnPillsLaidOut(object? sender, EventArgs e)
    {
        LayoutUpdated -= OnPillsLaidOut;
        _awaitsPills = false;
        UpdatePills();
    }

    /// <summary>
    /// Les morceaux d'un trou, ligne par ligne, dans le repère du document : un trou qui passe à la ligne a une pilule par
    /// ligne, et deux morceaux qui se suivent sur une ligne n'en font qu'une.
    /// </summary>
    private static void AddPills(List<HolePill> pills, TextHole hole, IReadOnlyList<Run> runs, ScrollViewer scroller)
    {
        var first = pills.Count;
        foreach (var run in runs)
        {
            var at = run.ContentStart;
            var end = run.ContentEnd;
            while (at.CompareTo(end) < 0)
            {
                var following = at.GetLineStartPosition(1);
                var stop = following is null || following.CompareTo(end) > 0 || following.CompareTo(at) <= 0 ? end : following;
                var left = at.GetCharacterRect(LogicalDirection.Forward);
                var right = stop.GetCharacterRect(LogicalDirection.Backward);
                if (!left.IsEmpty && !right.IsEmpty && double.IsFinite(left.Top) && double.IsFinite(right.Right) && right.Right - left.Left >= 1)
                {
                    var inset = left.Height * PillInset;
                    var place = new Rect(
                        left.Left - PillSide + scroller.HorizontalOffset,
                        left.Top + inset + scroller.VerticalOffset,
                        right.Right - left.Left + (2 * PillSide),
                        Math.Max(1, left.Height - (2 * inset)));
                    if (pills.Count > first && Math.Abs(pills[^1].Place.Top - place.Top) < 1 && place.Left - pills[^1].Place.Right < (2 * PillSide) + 1)
                    {
                        pills[^1] = pills[^1] with { Place = Rect.Union(pills[^1].Place, place) };
                    }
                    else
                    {
                        pills.Add(new HolePill(hole.Key, place, hole.PassageId is not null));
                    }
                }
                at = stop;
            }
        }
    }
}
