using System.Globalization;
using System.Net;
using CsCheck;
using KyfRev.Domain.Exercises;

namespace KyfRev.Domain.Tests;

/// <summary>
/// Les exercices qui changent à chaque fois (rangée 33D) : chaque énoncé tiré a des réponses justes, vérifiées contre un calcul
/// indépendant (<see cref="IPNetwork"/> pour les réseaux, <see cref="Convert"/> pour les bases), et sa correction dit d'où
/// viennent les erreurs les plus courantes.
/// </summary>
[TestClass]
public sealed class ExerciseTests
{
    private static readonly DateOnly Day = new(2026, 11, 29);

    private static ExerciseBlock Block(string arguments, string body = "") => ExerciseBlock.Parse(arguments, body);

    private static uint Address(string text) => Ipv4.TryParse(text, out var address) ? address : throw new AssertFailedException($"« {text} » n'est pas une adresse");

    /// <summary>L'adresse et le préfixe donnés par l'énoncé d'un sous-réseau.</summary>
    private static (uint Address, int Prefix) Given(Exercise exercise)
    {
        var given = exercise.Statement.Single(part => part.Style == ExerciseStyle.Value).Text;
        Assert.IsTrue(ExerciseAnswers.TryNetwork(given, out var network), given);
        return network;
    }

    [TestMethod]
    public void The_mockup_subnet_is_corrected_as_drawn()
    {
        var exercise = SubnetExercise.Of(Address("172.16.45.130"), 26);

        Assert.AreEqual("Un poste a l'adresse 172.16.45.130/26.", exercise.StatementText);
        Assert.AreEqual("172.16.45.128|172.16.45.191|172.16.45.129|62", string.Join("|", exercise.Fields.Select(field => field.Expected)));
        Assert.AreEqual("Adresse du réseau|Adresse de diffusion|Première adresse utilisable|Nombre d'hôtes utilisables", string.Join("|", exercise.Fields.Select(field => field.Label)));
        var steps = exercise.Steps.Select(step => ExercisePart.Flat(step)).ToList();
        Assert.AreEqual("/26 : 26 bits pour le réseau, le masque vaut 255.255.255.192.", steps[0]);
        Assert.AreEqual("Le dernier octet avance par pas de 256 − 192 = 64 : 0, 64, 128, 192.", steps[1]);
        Assert.AreEqual("130 est entre 128 et 191 : réseau 172.16.45.128, diffusion 172.16.45.191. Les adresses utilisables vont de 172.16.45.129 à 172.16.45.190.", steps[2]);
        Assert.AreEqual("Hôtes : 2^(32 − 26) − 2 = 64 − 2 = 62.", steps[3]);
        Assert.AreEqual("Hôtes : 2 puissance 32 − 26  − 2 = 64 − 2 = 62.", ExercisePart.Spoken(exercise.Steps[3]));

        var correction = exercise.Correct(["172.16.45.128", "172.16.45.191", "172.16.45.129", "64"]);

        Assert.AreEqual(3, correction.Right);
        Assert.AreEqual(4, correction.Total);
        Assert.IsTrue(correction.Fields[3] is { IsRight: false, Note: "Votre 64 compte aussi le réseau et la diffusion." });
        Assert.AreEqual("Votre 64 compte aussi le réseau et la diffusion.", correction.NotesOf(3).Single());
        Assert.IsFalse(correction.NotesOf(2).Any());
    }

    [TestMethod]
    public void A_whole_octet_mask_is_explained_without_a_step()
    {
        var exercise = SubnetExercise.Of(Address("10.20.30.40"), 16);

        Assert.AreEqual("10.20.0.0|10.20.255.255|10.20.0.1|65 534", string.Join("|", exercise.Fields.Select(field => field.Expected)));
        Assert.AreEqual("Le masque couvre 2 octets en entier : le réseau les garde, les octets suivants passent à 0, et à 255 pour la diffusion.", ExercisePart.Flat(exercise.Steps[1]));
        Assert.IsTrue(exercise.Fields[3].Accepts("65534"));
        Assert.IsTrue(exercise.Fields[3].Accepts("65 534"));
    }

    [TestMethod]
    public void A_fine_step_shows_only_the_blocks_around_the_address()
    {
        var exercise = SubnetExercise.Of(Address("192.168.1.77"), 29);

        Assert.AreEqual("Le dernier octet avance par pas de 256 − 248 = 8 : …, 64, 72, 80, ….", ExercisePart.Flat(exercise.Steps[1]));
        Assert.AreEqual(
            "77 est entre 72 et 79 : réseau 192.168.1.72, diffusion 192.168.1.79. Les adresses utilisables vont de 192.168.1.73 à 192.168.1.78.",
            ExercisePart.Flat(exercise.Steps[2]));
        var low = SubnetExercise.Of(Address("192.168.1.3"), 29);
        Assert.AreEqual("Le dernier octet avance par pas de 256 − 248 = 8 : 0, 8, ….", ExercisePart.Flat(low.Steps[1]));
        var high = SubnetExercise.Of(Address("192.168.1.250"), 29);
        Assert.AreEqual("Le dernier octet avance par pas de 256 − 248 = 8 : …, 240, 248.", ExercisePart.Flat(high.Steps[1]));
        var third = SubnetExercise.Of(Address("172.16.77.9"), 20);
        Assert.IsTrue(ExercisePart.Flat(third.Steps[1]).StartsWith("Le troisième octet avance par pas de 256 − 240 = 16", StringComparison.Ordinal));
        Assert.IsTrue(ExercisePart.Flat(third.Steps[2]).Contains("(les octets suivants passent à 0, et à 255 pour la diffusion)", StringComparison.Ordinal));
        Assert.IsTrue(ExercisePart.Flat(SubnetExercise.Of(Address("10.200.0.1"), 9).Steps[1]).StartsWith("Le deuxième octet", StringComparison.Ordinal));
    }

    [TestMethod]
    [DataRow(0, "172.16.45.130", "Votre 172.16.45.130 est l'adresse du poste : mettez à 0 les bits d'hôte.")]
    [DataRow(0, "172.16.45.191", "Votre 172.16.45.191 est la diffusion : le réseau est la première adresse du bloc.")]
    [DataRow(0, "172.16.45.129", "Votre 172.16.45.129 est la première adresse utilisable : le réseau est juste avant.")]
    [DataRow(0, "172.16.45.64", "Votre 172.16.45.64 n'est pas dans le bloc du poste : de 172.16.45.128 à 172.16.45.191.")]
    [DataRow(0, "172.16.45.300", "« 172.16.45.300 » n'est pas une adresse IPv4 : quatre nombres de 0 à 255 séparés par des points.")]
    [DataRow(1, "172.16.45.128", "Votre 172.16.45.128 est le réseau : la diffusion est la dernière adresse du bloc.")]
    [DataRow(1, "172.16.45.192", "Votre 172.16.45.192 est déjà le réseau suivant : la diffusion est juste avant.")]
    [DataRow(1, "172.16.45.190", "Votre 172.16.45.190 est la dernière adresse utilisable : la diffusion vient juste après.")]
    [DataRow(2, "172.16.45.128", "Votre 172.16.45.128 est l'adresse du réseau : la première utilisable vient juste après.")]
    [DataRow(2, "172.16.45.130", "Votre 172.16.45.130 est l'adresse du poste, pas la première du bloc.")]
    [DataRow(3, "63", "Votre 63 ne retire qu'une des deux adresses réservées : le réseau et la diffusion.")]
    [DataRow(3, "30", "Votre 30 est celui d'un /27 : il reste 32 − 26 = 6 bits pour les hôtes.")]
    [DataRow(3, "126", "Votre 126 est celui d'un /25 : il reste 32 − 26 = 6 bits pour les hôtes.")]
    [DataRow(3, "soixante", "« soixante » n'est pas un nombre.")]
    public void A_wrong_subnet_answer_says_where_it_comes_from(int field, string typed, string note)
    {
        var exercise = SubnetExercise.Of(Address("172.16.45.130"), 26);
        var answers = new string?[4];
        answers[field] = typed;

        var correction = exercise.Correct(answers);

        Assert.AreEqual(note, correction.Fields[field].Note);
        Assert.IsFalse(correction.Fields[field].IsRight);
    }

    [TestMethod]
    public void A_wrong_answer_without_a_known_cause_has_no_note()
    {
        var exercise = SubnetExercise.Of(Address("172.16.45.130"), 26);

        var correction = exercise.Correct(["172.16.45.140", "172.16.45.150", "172.16.45.160", "17"]);

        Assert.AreEqual(0, correction.Right);
        Assert.IsTrue(correction.Fields.All(field => field.Note is null && !field.IsEmpty));
        var empty = exercise.Correct([]);
        Assert.IsTrue(empty.Fields.All(field => field is { IsEmpty: true, IsRight: false, Note: null }));
    }

    /// <summary>Quel que soit l'énoncé tiré, ses réponses sont celles d'un calcul indépendant.</summary>
    [TestMethod]
    public void Any_drawn_subnet_has_the_right_mask_network_broadcast_range_and_hosts()
    {
        Gen.Select(Gen.ULong, Gen.Int[8, 30], Gen.Int[8, 30], Gen.Bool).Sample((seed, a, b, everywhere) =>
        {
            var low = Math.Min(a, b);
            var high = Math.Max(a, b);
            var block = Block("type=sous-reseau", $"masques: /{low} à /{high}\nadresses: {(everywhere ? "toutes" : "privées")}");
            var exercise = ExerciseDraw.Draw(ExerciseKind.Subnet, block, seed);
            var (address, prefix) = Given(exercise);
            Assert.IsTrue(prefix >= low && prefix <= high);

            var bytes = IPAddress.Parse(Ipv4.Format(address)).GetAddressBytes();
            var value = ((uint)bytes[0] << 24) | ((uint)bytes[1] << 16) | ((uint)bytes[2] << 8) | bytes[3];
            var mask = prefix == 0 ? 0u : uint.MaxValue << (32 - prefix);
            var network = new IPNetwork(new IPAddress(BitConverter.IsLittleEndian ? ReverseBytes(value & mask) : value & mask), prefix);
            var shown = exercise.Fields.Select(field => field.Expected).ToList();
            // IPNetwork tient le réseau : le poste y est, la diffusion aussi, l'adresse qui la suit non.
            Assert.IsTrue(network.Contains(IPAddress.Parse(Ipv4.Format(address))));
            Assert.AreEqual(network.BaseAddress.ToString(), shown[0]);
            Assert.IsTrue(network.Contains(IPAddress.Parse(shown[1])));
            Assert.IsTrue(network.Contains(IPAddress.Parse(shown[2])));
            Assert.IsTrue(Ipv4.TryParse(shown[1], out var broadcast) && (broadcast == uint.MaxValue || !network.Contains(IPAddress.Parse(Ipv4.Format(broadcast + 1)))));
            Assert.AreEqual(Ipv4.Format((value & mask) | ~mask), shown[1]);
            Assert.AreEqual(Ipv4.Format((value & mask) + 1), shown[2]);
            Assert.AreEqual((1L << (32 - prefix)) - 2, ExerciseAnswers.Value(AnswerFormat.Number, shown[3]));
            Assert.AreEqual(Ipv4.Format(mask), ExercisePart.Flat(exercise.Steps[0]).Split(" vaut ")[1].TrimEnd('.'));
            // Le poste n'est jamais le réseau ni la diffusion : la question a un sens.
            Assert.AreNotEqual(value & mask, value);
            Assert.AreNotEqual((value & mask) | ~mask, value);
            if (!everywhere)
            {
                Assert.IsTrue(IsPrivate(value & mask) && IsPrivate((value & mask) | ~mask), Ipv4.Format(value));
            }
            else
            {
                Assert.IsTrue(value >> 24 is >= 1 and <= 223 and not 127, Ipv4.Format(value));
            }
            var right = exercise.Correct([.. exercise.Fields.Select(field => field.Expected)]);
            Assert.AreEqual(right.Total, right.Right);
        });
    }

    private static uint ReverseBytes(uint value) => System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(value);

    private static bool IsPrivate(uint address) =>
        (address & 0xFF00_0000) == 0x0A00_0000 || (address & 0xFFF0_0000) == 0xAC10_0000 || (address & 0xFFFF_0000) == 0xC0A8_0000;

    [TestMethod]
    public void The_mockup_vlsm_is_corrected_in_order()
    {
        var exercise = VlsmExercise.Of(Address("192.168.10.0"), 24, [28, 60, 12]);

        Assert.AreEqual("Découpez 192.168.10.0/24 en sous-réseaux pour 28, 60 et 12 hôtes, du plus grand au plus petit, chacun à la suite du précédent.", exercise.StatementText);
        Assert.AreEqual("192.168.10.0/26|192.168.10.64/27|192.168.10.96/28", string.Join("|", exercise.Fields.Select(field => field.Expected)));
        Assert.AreEqual("Sous-réseau pour 60 hôtes|Sous-réseau pour 28 hôtes|Sous-réseau pour 12 hôtes", string.Join("|", exercise.Fields.Select(field => field.Label)));
        Assert.AreEqual("Du plus grand au plus petit : 60, 28 et 12.", ExercisePart.Flat(exercise.Steps[0]));
        Assert.AreEqual("60 hôtes : 60 + 2 = 62 adresses, il faut 2^(6) = 64 : /26, de 192.168.10.0 à 192.168.10.63.", ExercisePart.Flat(exercise.Steps[1]));
        Assert.IsTrue(exercise.Fields[1].Accepts(" 192.168.10.64 / 27 "));

        var correction = exercise.Correct(["192.168.10.0/27", "192.168.10.64/26", "/28"]);

        Assert.AreEqual("Votre /27 ne laisse que 30 hôtes : trop peu pour 60.", correction.Fields[0].Note);
        Assert.AreEqual("Votre /26 laisse 62 hôtes : /27 suffit, avec 30.", correction.Fields[1].Note);
        Assert.AreEqual("Donnez aussi l'adresse où le bloc commence, comme « 192.168.10.96/28 ».", correction.Fields[2].Note);
        var places = exercise.Correct(["192.168.10.128/26", "192.168.10.32/27", "pas un réseau"]);
        Assert.AreEqual("Le premier bloc commence au début du réseau : à 192.168.10.0.", places.Fields[0].Note);
        Assert.AreEqual("Ce bloc commence juste après le précédent : à 192.168.10.64.", places.Fields[1].Note);
        Assert.AreEqual("« pas un réseau » n'est pas un réseau : une adresse, une barre et un préfixe, comme « 192.168.10.96/28 ».", places.Fields[2].Note);
        Assert.AreEqual("Votre /31 ne laisse que 0 hôtes : trop peu pour 60.", exercise.Correct(["192.168.10.0/31"]).Fields[0].Note);
    }

    /// <summary>Quel que soit l'énoncé tiré, les sous-réseaux tiennent dans le réseau, à la suite, sans se chevaucher, au plus juste.</summary>
    [TestMethod]
    public void Any_drawn_vlsm_fits_in_order_without_overlap()
    {
        Gen.Select(Gen.ULong, Gen.Int[16, 28], Gen.Int[2, 5]).Sample((seed, prefix, needs) =>
        {
            var block = Block("type=vlsm", $"reseau: /{prefix}\nbesoins: {needs}");
            var exercise = ExerciseDraw.Draw(ExerciseKind.Vlsm, block, seed);
            var given = exercise.Statement.First(part => part.Style == ExerciseStyle.Value).Text;
            Assert.IsTrue(ExerciseAnswers.TryNetwork(given, out var basis));
            Assert.AreEqual(prefix, basis.Prefix);
            Assert.AreEqual(basis.Address, basis.Address & Ipv4.Mask(prefix));
            var hosts = exercise.Statement.Where(part => part.Style == ExerciseStyle.Value).Skip(1).Select(part => int.Parse(part.Text, CultureInfo.InvariantCulture)).ToList();
            Assert.IsTrue(hosts.Count >= 2 && hosts.Count <= needs);
            Assert.AreEqual(hosts.Count, hosts.Distinct().Count());
            Assert.AreEqual(hosts.Count, exercise.Fields.Length);
            var end = basis.Address;
            var previous = int.MaxValue;
            for (var index = 0; index < exercise.Fields.Length; index++)
            {
                Assert.IsTrue(ExerciseAnswers.TryNetwork(exercise.Fields[index].Expected, out var subnet));
                var wanted = int.Parse(exercise.Fields[index].Label.Split(' ')[2], CultureInfo.InvariantCulture);
                Assert.IsTrue(wanted < previous, "du plus grand au plus petit");
                previous = wanted;
                var size = Ipv4.Size(subnet.Prefix);
                Assert.IsTrue(size >= wanted + 2 && size / 2 < wanted + 2, "au plus juste");
                Assert.AreEqual(end, subnet.Address, "à la suite du précédent");
                Assert.AreEqual(subnet.Address, subnet.Address & Ipv4.Mask(subnet.Prefix), "aligné");
                end = (uint)(subnet.Address + size);
                Assert.IsTrue(end - basis.Address <= Ipv4.Size(prefix), "dans le réseau");
            }
            var right = exercise.Correct([.. exercise.Fields.Select(field => field.Expected)]);
            Assert.AreEqual(right.Total, right.Right);
        });
    }

    [TestMethod]
    public void Needs_that_do_not_fit_fall_back_to_two_halves()
    {
        // Une graine qui ne tire que des besoins déjà pris finit sur les deux moitiés.
        var needs = VlsmExercise.Needs(new ExerciseRandom(7), 4, 5);

        Assert.IsTrue(needs.Length >= 2);
        Assert.AreEqual(2, VlsmExercise.BitsFor(1));
        Assert.AreEqual(2, VlsmExercise.BitsFor(2));
        Assert.AreEqual(3, VlsmExercise.BitsFor(3));
        Assert.AreEqual(6, VlsmExercise.BitsFor(62));
        Assert.AreEqual(7, VlsmExercise.BitsFor(63));
    }

    [TestMethod]
    public void The_mockup_conversions_are_corrected()
    {
        var binary = ConversionExercise.Of(false, 8, [(200, true), (181, false)]);
        Assert.AreEqual("11001000", binary.Fields[0].Expected);
        Assert.AreEqual("200 en binaire", binary.Fields[0].Label);
        Assert.AreEqual("10110101 en décimal", binary.Fields[1].Label);
        Assert.AreEqual("200 = 128 + 64 + 8 : un 1 pour 128, 64 et 8, un 0 ailleurs, donc 11001000.", ExercisePart.Flat(binary.Steps[0]));
        Assert.AreEqual("10110101 : les 1 valent 128, 32, 16, 4 et 1, donc 128 + 32 + 16 + 4 + 1 = 181.", ExercisePart.Flat(binary.Steps[1]));
        Assert.IsTrue(binary.Fields[0].Accepts("1100 1000"));
        Assert.IsTrue(binary.Fields[0].Accepts("0b11001000"));
        var hex = ConversionExercise.Of(true, 2, [(172, false), (172, true), (500, true)]);
        Assert.AreEqual("0xAC en décimal", hex.Fields[0].Label);
        Assert.AreEqual("0xAC = 10 × 16 + 12 = 172 (A vaut 10 et C vaut 12).", ExercisePart.Flat(hex.Steps[0]));
        Assert.AreEqual("172 : 172 ÷ 16 = 10 reste 12 (C) ; 10 ÷ 16 = 0 reste 10 (A) : les restes lus du dernier au premier donnent 0xAC.", ExercisePart.Flat(hex.Steps[1]));
        Assert.IsTrue(hex.Fields[1].Accepts("ac"));
        Assert.IsTrue(hex.Fields[1].Accepts("ACh"));
        Assert.IsTrue(hex.Fields[1].Accepts("0x0ac"));
        Assert.AreEqual("0x1F4", hex.Fields[2].Expected);
        Assert.AreEqual("0x10 = 1 × 16 = 16.", ExercisePart.Flat(ConversionExercise.Of(true, 2, [(16, false)]).Steps[0]));
        Assert.AreEqual("8 : 8 ÷ 16 = 0 reste 8 : le reste donne 0x8.", ExercisePart.Flat(ConversionExercise.Of(true, 1, [(8, true)]).Steps[0]));
        Assert.AreEqual("01000000 : un seul 1, qui vaut 64, donc 64.", ExercisePart.Flat(ConversionExercise.Of(false, 8, [(64, false)]).Steps[0]));
        Assert.AreEqual("0010 1101 0011", ConversionExercise.Written(false, 12, 0x2D3));
    }

    [TestMethod]
    [DataRow(false, 200, true, "00010011", "Votre réponse est à l'envers : le bit qui vaut le plus s'écrit à gauche.")]
    [DataRow(false, 200, true, "11000000", "Votre réponse vaut 192 : il manque le bit de 8.")]
    [DataRow(false, 200, true, "11011000", "Votre réponse vaut 216 : le bit de 16 est à 1 de trop.")]
    [DataRow(false, 200, true, "11111111", "Votre réponse vaut 255 en décimal.")]
    [DataRow(false, 200, true, "12", "« 12 » ne s'écrit pas en binaire : seulement des 0 et des 1.")]
    [DataRow(false, 200, false, "192", "Il manque 8 : le bit de 8 est à 1.")]
    [DataRow(false, 200, false, "232", "32 de trop : le bit de 32 est à 0.")]
    [DataRow(false, 200, false, "deux cents", "« deux cents » n'est pas un nombre décimal.")]
    [DataRow(true, 172, true, "CA", "Votre réponse est à l'envers : le chiffre qui vaut le plus s'écrit à gauche.")]
    [DataRow(true, 172, true, "AB", "Votre réponse vaut 171 en décimal.")]
    [DataRow(true, 172, true, "0xCA", "Votre réponse est à l'envers : le chiffre qui vaut le plus s'écrit à gauche.")]
    [DataRow(true, 172, true, "B", "Votre réponse vaut 11 en décimal.")]
    [DataRow(true, 172, true, "G2", "« G2 » ne s'écrit pas en hexadécimal : des chiffres de 0 à 9 et des lettres de A à F.")]
    [DataRow(true, 37, false, "25", "Vous avez lu 0x25 comme un nombre décimal : chaque chiffre compte 16 fois plus que celui de sa droite.")]
    public void A_wrong_conversion_says_where_it_comes_from(bool hexadecimal, int value, bool toBase, string typed, string note)
    {
        var exercise = ConversionExercise.Of(hexadecimal, hexadecimal ? 2 : 8, [(value, toBase)]);

        Assert.AreEqual(note, exercise.Correct([typed]).Fields[0].Note);
    }

    [TestMethod]
    public void A_wrong_conversion_without_a_known_cause_has_no_note() =>
        Assert.IsNull(ConversionExercise.Of(true, 2, [(172, false)]).Correct(["100"]).Fields[0].Note);

    /// <summary>Quel que soit le nombre tiré, sa conversion est celle de <see cref="Convert"/>, dans les deux sens.</summary>
    [TestMethod]
    public void Any_drawn_conversion_matches_the_framework()
    {
        Gen.Select(Gen.ULong, Gen.Bool, Gen.Int[1, 16], Gen.Int[1, 6]).Sample((seed, hexadecimal, width, questions) =>
        {
            var block = hexadecimal
                ? Block("type=hexadecimal", $"chiffres: {Math.Min(width, 4)}\nquestions: {questions}")
                : Block("type=binaire", $"bits: {Math.Max(width, 4)}\nquestions: {questions}");
            var exercise = ExerciseDraw.Draw(hexadecimal ? ExerciseKind.Hexadecimal : ExerciseKind.Binary, block, seed);
            Assert.AreEqual(questions, exercise.Fields.Length);
            Assert.AreEqual(exercise.Fields.Length, exercise.Fields.Select(field => field.Label).Distinct().Count());
            foreach (var field in exercise.Fields)
            {
                var asked = field.Label[..field.Label.IndexOf(" en ", StringComparison.Ordinal)];
                if (field.Format == AnswerFormat.Number)
                {
                    var source = asked.Replace(" ", string.Empty, StringComparison.Ordinal);
                    var value = hexadecimal ? Convert.ToInt32(source[2..], 16) : Convert.ToInt32(source, 2);
                    var shown = field.Expected;
                    Assert.AreEqual(value.ToString(CultureInfo.InvariantCulture), shown);
                }
                else
                {
                    var value = int.Parse(asked, CultureInfo.InvariantCulture);
                    var written = field.Expected.Replace(" ", string.Empty, StringComparison.Ordinal);
                    Assert.AreEqual(value, hexadecimal ? Convert.ToInt32(written[2..], 16) : Convert.ToInt32(written, 2));
                    Assert.IsTrue(field.Accepts(hexadecimal ? value.ToString("x", CultureInfo.InvariantCulture) : Convert.ToString(value, 2)));
                    Assert.IsFalse(field.Accepts(hexadecimal ? (value + 1).ToString("X", CultureInfo.InvariantCulture) : Convert.ToString(value + 1, 2)));
                }
            }
        });
    }

    [TestMethod]
    public void The_same_day_and_block_give_the_same_statement_and_another_variant_another()
    {
        var block = Block("type=sous-reseau");

        var first = ExerciseDraw.Draw(block, Day, "fiche#0");
        var again = ExerciseDraw.Draw(block, Day, "fiche#0");
        var statements = Enumerable.Range(0, 8).Select(variant => ExerciseDraw.Draw(block, Day, "fiche#0", variant)!.StatementText).ToHashSet(StringComparer.Ordinal);
        var tomorrow = Enumerable.Range(1, 8).Select(days => ExerciseDraw.Draw(block, Day.AddDays(days), "fiche#0")!.StatementText).ToHashSet(StringComparer.Ordinal);

        Assert.AreEqual(first!.StatementText, again!.StatementText);
        Assert.IsTrue(statements.Count > 4, "une autre variante, un autre énoncé");
        Assert.IsTrue(tomorrow.Count > 4 && !tomorrow.All(statement => statement == first.StatementText), "un autre jour, un autre énoncé");
        Assert.AreNotEqual(ExerciseDraw.Seed(Day, "fiche#0", 0), ExerciseDraw.Seed(Day, "fiche#1", 0));
        Assert.AreEqual(ExerciseDraw.Seed(Day, "fiche#0", 0), ExerciseDraw.Seed(Day, "fiche#0", 0));
        Assert.IsNull(ExerciseDraw.Draw(Block("type=ipv6"), Day, "fiche#0"));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => ExerciseDraw.Draw((ExerciseKind)9, block, 1));
    }

    [TestMethod]
    [DataRow("type=sous-reseau", ExerciseKind.Subnet)]
    [DataRow("type=Sous-Réseau", ExerciseKind.Subnet)]
    [DataRow("type=\"ipv4\"", ExerciseKind.Subnet)]
    [DataRow("titre=x type=vlsm", ExerciseKind.Vlsm)]
    [DataRow("TYPE=binaire", ExerciseKind.Binary)]
    [DataRow("type=hexadécimal", ExerciseKind.Hexadecimal)]
    [DataRow("type=hex", ExerciseKind.Hexadecimal)]
    public void The_type_is_read_without_accents_or_case(string arguments, ExerciseKind kind) =>
        Assert.AreEqual(kind, Block(arguments).Kind);

    [TestMethod]
    public void A_missing_or_unknown_type_is_kept_as_written()
    {
        Assert.IsNull(Block("").Kind);
        Assert.AreEqual(string.Empty, Block(null!).TypeText);
        Assert.AreEqual("ipv6", Block("type=ipv6").TypeText);
        Assert.IsNull(Block("=ipv6 type").Kind);
        Assert.AreEqual("sous-reseau", ExerciseBlock.NameOf(ExerciseKind.Subnet));
        Assert.AreEqual("hexadecimal", ExerciseBlock.NameOf(ExerciseKind.Hexadecimal));
    }

    [TestMethod]
    public void Settings_are_read_line_by_line_and_kept_in_range()
    {
        var block = ExerciseBlock.Parse("type=sous-reseau", "masques: /30 à /24\nAdresses : Privées\nune ligne sans clé\n: vide\nvide:\nbits: 40\nquestions: deux");

        Assert.AreEqual((24, 30), block.Range("masques", 8, 30, (1, 1)));
        Assert.AreEqual("privees", block.Setting("adresses"));
        Assert.IsNull(block.Setting("vide"));
        Assert.AreEqual(16, block.Number("bits", 4, 16, 8));
        Assert.AreEqual(3, block.Number("questions", 1, 6, 3));
        Assert.AreEqual((5, 9), block.Range("absent", 1, 9, (5, 9)));
        Assert.AreEqual((26, 26), ExerciseBlock.Parse("type=sous-reseau", "masques: /26").Range("masques", 8, 30, (24, 30)));
        Assert.AreEqual((8, 30), ExerciseBlock.Parse("type=sous-reseau", "masques: 2-99").Range("masques", 8, 30, (24, 30)));
        Assert.AreEqual((24, 30), ExerciseBlock.Parse("type=sous-reseau", "masques: 99999999999").Range("masques", 8, 30, (24, 30)));
    }

    [TestMethod]
    [DataRow("192.168.1.1", true)]
    [DataRow(" 10.0.0.255 ", true)]
    [DataRow("0.0.0.0", true)]
    [DataRow("192.168.01.1", false)]
    [DataRow("192.168.1.256", false)]
    [DataRow("192.168.1", false)]
    [DataRow("192.168.1.1.1", false)]
    [DataRow("192.168..1", false)]
    [DataRow("192.168.a.1", false)]
    [DataRow("1922.168.1.1", false)]
    [DataRow(null, false)]
    public void An_address_is_four_numbers_without_leading_zero(string? text, bool valid) =>
        Assert.AreEqual(valid, Ipv4.TryParse(text, out _));

    [TestMethod]
    public void Answers_are_read_in_their_format()
    {
        Assert.IsTrue(ExerciseAnswers.Same(AnswerFormat.Address, "10.0.0.1", "10.0.0.1 "));
        Assert.IsFalse(ExerciseAnswers.Same(AnswerFormat.Address, "10.0.0.1", null));
        Assert.IsFalse(ExerciseAnswers.Same(AnswerFormat.Network, "10.0.0.0/8", "10.0.0.0/33"));
        Assert.IsFalse(ExerciseAnswers.Same(AnswerFormat.Network, "10.0.0.0/8", "10.0.0.0"));
        Assert.IsFalse(ExerciseAnswers.Same(AnswerFormat.Network, "10.0.0.0/8", "10.0.0/8"));
        Assert.IsFalse(ExerciseAnswers.TryNetwork(null, out _));
        Assert.IsTrue(ExerciseAnswers.Same(AnswerFormat.Number, "1 024", "1 024"));
        Assert.IsTrue(ExerciseAnswers.Same(AnswerFormat.Number, "1024", "1 024"));
        Assert.IsFalse(ExerciseAnswers.Same(AnswerFormat.Number, "12", "-12"));
        Assert.IsNull(ExerciseAnswers.Value(AnswerFormat.Binary, ""));
        Assert.IsNull(ExerciseAnswers.Value(AnswerFormat.Hexadecimal, "0x"));
        Assert.IsNull(ExerciseAnswers.Value(AnswerFormat.Address, "1"));
        Assert.IsNull(ExerciseAnswers.Value(AnswerFormat.Number, null));
        Assert.AreEqual(5L, ExerciseAnswers.Value(AnswerFormat.Binary, "0B101"));
        Assert.AreEqual(0xFFL, ExerciseAnswers.Value(AnswerFormat.Hexadecimal, "ffH"));
        Assert.AreEqual(26, Ipv4.PrefixOf(Ipv4.Mask(26)));
        Assert.IsNull(Ipv4.PrefixOf(0xFF00_FF00));
        Assert.AreEqual(0u, Ipv4.Mask(0));
        Assert.AreEqual(45, Ipv4.Octet(Address("172.16.45.130"), 2));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Ipv4.Mask(33));
    }

    [TestMethod]
    public void Parts_are_read_and_spoken()
    {
        ExercisePart[] parts = [new("2"), new("6", ExerciseStyle.Superscript), new(" = "), new("64", ExerciseStyle.Value)];

        Assert.AreEqual("2^(6) = 64", ExercisePart.Flat(parts));
        Assert.AreEqual("2 puissance 6  = 64", ExercisePart.Spoken(parts));
        Assert.ThrowsExactly<ArgumentNullException>(() => ExercisePart.Flat(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => ExercisePart.Spoken(null!));
    }

    [TestMethod]
    public void Lists_and_numbers_are_written_in_french()
    {
        Assert.AreEqual(string.Empty, ExerciseDraw.List([]));
        Assert.AreEqual("a", ExerciseDraw.List(["a"]));
        Assert.AreEqual("a et b", ExerciseDraw.List(["a", "b"]));
        Assert.AreEqual("a, b et c", ExerciseDraw.List(["a", "b", "c"]));
        Assert.AreEqual("16 777 214", ExerciseDraw.Number(16_777_214));
    }
}
