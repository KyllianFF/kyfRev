using KyfRev.Presentation.Wpf.Pages;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>Le tirage de l'indice d'un trou quand on hésite (rangée 39) : la part des lettres, les paliers, le jour.</summary>
[TestClass]
public sealed class HoleHintTests
{
    private static readonly DateOnly Day = new(2026, 11, 30);

    [TestMethod]
    public void Short_words_stay_hidden_and_longer_ones_show_some_letters_but_never_all()
    {
        Assert.AreEqual(0, HoleHint.CountShown(1, 0.7));
        Assert.AreEqual(0, HoleHint.CountShown(2, 0.7), "un mot de deux lettres reste caché");
        Assert.AreEqual(1, HoleHint.CountShown(3, 0.3), "au moins une lettre");
        Assert.AreEqual(2, HoleHint.CountShown(3, 0.7), "jamais toutes");
        Assert.AreEqual(3, HoleHint.CountShown(10, 0.3));
        Assert.AreEqual(5, HoleHint.CountShown(10, 0.5));
        Assert.AreEqual(7, HoleHint.CountShown(10, 0.7));

        for (var tier = 0; tier < HoleHint.Tiers; tier++)
        {
            var signs = HoleHint.Of("la membrane plasmique, l'ADN 1789", "gras:0", Day, tier);
            Assert.AreEqual("la membrane plasmique, l'ADN 1789".Length, signs.Count);
            var words = HoleHint.Written(signs).Split(' ', ',', '\'');
            Assert.AreEqual("__", words[0]);
            Assert.AreEqual(8 - HoleHint.CountShown(8, HoleHint.Shares[tier]), words[1].Count(sign => sign == '_'), "membrane");
            Assert.AreEqual(4 - HoleHint.CountShown(4, HoleHint.Shares[tier]), words[^1].Count(sign => sign == '_'), "un nombre compte comme un mot");
            Assert.IsTrue(signs.Where(sign => !sign.IsLetter).All(sign => sign.Shown), "espaces, virgules et apostrophes se voient");
        }
    }

    [TestMethod]
    public void A_higher_tier_adds_letters_and_the_draw_holds_for_the_day()
    {
        const string sentence = "une interface réseau configurée en trunk";
        var tiers = Enumerable.Range(0, HoleHint.Tiers).Select(tier => HoleHint.Of(sentence, "gras:3", Day, tier)).ToList();
        for (var tier = 1; tier < tiers.Count; tier++)
        {
            for (var index = 0; index < sentence.Length; index++)
            {
                Assert.IsTrue(!tiers[tier - 1][index].Shown || tiers[tier][index].Shown, "une lettre montrée le reste au palier suivant");
            }
            Assert.IsGreaterThan(tiers[tier - 1].Count(sign => sign.Shown), tiers[tier].Count(sign => sign.Shown));
        }
        Assert.AreEqual(HoleHint.Written(tiers[0]), HoleHint.Written(HoleHint.Of(sentence, "gras:3", Day, 0)), "le même trou, le même jour : le même indice");
        Assert.AreNotEqual(HoleHint.Written(tiers[0]), HoleHint.Written(HoleHint.Of(sentence, "gras:3", Day.AddDays(1), 0)), "un autre jour, un autre tirage");
        Assert.AreEqual(HoleHint.Written(tiers[^1]), HoleHint.Written(HoleHint.Of(sentence, "gras:3", Day, 99)), "au-delà du dernier palier, le dernier");
        Assert.AreEqual(string.Empty, HoleHint.Written(HoleHint.Of(string.Empty, "gras:3", Day, 0)));
    }
}
