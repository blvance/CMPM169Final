using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

public static class DoorPoemWriter
{
    private const int MaximumExpansionDepth = 16;

    private static readonly Regex SymbolPattern =
        new Regex("<([a-z_]+)>", RegexOptions.Compiled);

    // Each key is a grammar nonterminal; each value is one possible production.
    private static readonly Dictionary<string, string[]> Grammar =
        new Dictionary<string, string[]>
        {
            {
                "poem", new[]
                {
                    "<line_one>\n<line_two>\n<line_three>",
                    "<line_one>\n<line_four>\n<line_three>",
                    "<line_two>\n<line_four>\n<line_three>",
                    "<line_one>\n<line_two>\n<line_five>\n<line_three>",
                    "<line_six>\n<line_two>\n<line_four>\n<line_three>",
                    "<line_one>\n<line_four>\n<line_five>\n<line_three>",
                    "<line_two>\n<line_six>\n<line_three>",
                    "<line_one>\n<line_two>\n<line_four>\n<line_five>\n<line_three>",
                    "<line_seven>\n<line_two>\n<line_three>",
                    "<line_eight>\n<line_five>\n<line_three>"
                }
            },
            {
                "line_one", new[]
                {
                    "At <place>, <subject> <verb>.",
                    "Beyond <threshold>, <subject> <verb>.",
                    "Under <place>, <subject> <verb>.",
                    "At <time>, <subject> <verb>.",
                    "At the edge of <place>, <subject> <verb>.",
                    "Under <place>, <plural_subject> <plural_verb>.",
                    "The <adjective> silence waits beside <threshold>.",
                    "<subject> moves through <place> without a sound.",
                    "Between one breath and the next, <subject> <verb>.",
                    "Beyond <threshold>, the air remembers <something>.",
                    "The door opens onto <place>, where <subject> <verb>.",
                    "The <thing> lies waiting beneath <place>."
                }
            },
            {
                "line_two", new[]
                {
                    "<detail> drifts past <object>.",
                    "<detail> gathers beneath <place>.",
                    "The <adjective> <thing> hums in the dark.",
                    "Someone left <object> beside <threshold>.",
                    "The floor remembers <something>.",
                    "The <color> light sleeps inside the wall.",
                    "Beyond <threshold>, the air smells of <scent>.",
                    "<weather> taps softly against the stone.",
                    "A thin echo wanders through <place>.",
                    "Dust draws a map around <object>.",
                    "The old stones are warm with <something>.",
                    "The <thing> turns slowly in the unseen air.",
                    "From below, a quiet voice calls your name."
                }
            },
            {
                "line_three", new[]
                {
                    "Leave <something> behind, and <closing>.",
                    "Take <something> with you; <closing>.",
                    "When the door returns, <closing>.",
                    "Remember this: <closing>.",
                    "Fold the silence away; <closing>.",
                    "Even now, <closing>.",
                    "If you listen closely, <closing>.",
                    "Go gently. <closing>."
                }
            },
            {
                "line_four", new[]
                {
                    "The walls keep <something> from the rain.",
                    "A quiet footstep answers from <place>.",
                    "Somewhere, <subject> <verb> once more.",
                    "One window looks out on <place>.",
                    "The passage bends around <object>.",
                    "No clock can measure the time beneath <place>.",
                    "The dust gathers wherever <subject> <verb>.",
                    "Behind the stone, <plural_subject> <plural_verb>.",
                    "A small warmth remains near <threshold>.",
                    "Nothing moves except the shadow of <thing>."
                }
            },
            {
                "line_five", new[]
                {
                    "Count the lights until they become <something>.",
                    "A name is written in <color> dust.",
                    "The map ends here, but the hallway continues.",
                    "Someone has been keeping the rain in a jar.",
                    "Listen: <sound> comes from <place>.",
                    "The <adjective> door remembers every hand.",
                    "For a moment, the dark smells of <scent>.",
                    "The <thing> keeps watch beside the stairs.",
                    "The ceiling holds a sky with no stars.",
                    "Footprints gather, then forget which way they came."
                }
            },
            {
                "line_six", new[]
                {
                    "At <time>, the <thing> begins to turn.",
                    "The rain carries <something> through the cracks.",
                    "A quiet voice asks what you have forgotten.",
                    "Somewhere beyond <threshold>, <plural_subject> <plural_verb>.",
                    "The air is full of <sound> and old dust.",
                    "A pale reflection follows <subject> through <place>.",
                    "Tonight, the stones are listening.",
                    "The hallway holds its breath."
                }
            },
            {
                "line_seven", new[]
                {
                    "At <place>, even the shadows <plural_verb>.",
                    "The first thing you hear is <sound>.",
                    "The <color> thread leads toward <threshold>.",
                    "Here, <subject> <transitive_verb> <thing>.",
                    "The walls are older than <something>."
                }
            },
            {
                "line_eight", new[]
                {
                    "The room keeps a little space for <something>.",
                    "Before you enter, <subject> <verb>.",
                    "The <thing> waits where the corridor forgets its name.",
                    "The quiet has been here longer than you."
                }
            },
            {
                "place", new[]
                {
                    "the room of blue dust",
                    "a hallway beneath the roots",
                    "the house that forgot its windows",
                    "the last stair before morning",
                    "a garden behind the stone",
                    "the room under the frozen lake",
                    "a station where no trains arrive",
                    "the orchard at the end of the hall",
                    "a shore buried beneath the house",
                    "the attic of a sleeping giant",
                    "a city made of folded paper",
                    "the place where the rain begins",
                    "a kitchen lit by distant stars",
                    "the corridor behind yesterday",
                    "a field of unclaimed keys",
                    "the library beneath the floor",
                    "a house standing in the snow",
                    "the quiet side of the moon"
                }
            },
            {
                "threshold", new[]
                {
                    "the narrow door",
                    "the sleeping arch",
                    "the red threshold",
                    "the wall with no shadow",
                    "the door beneath the stairs",
                    "the arch of pale stone",
                    "the last door on the left",
                    "the seam in the dark",
                    "the gate that opens inward",
                    "the doorway full of rain",
                    "the little door in the sky",
                    "the entrance with no handle"
                }
            },
            {
                "subject", new[]
                {
                    "the blue lantern",
                    "a patient moth",
                    "the quiet bell",
                    "the last traveler",
                    "a room without windows",
                    "the keeper of small flames",
                    "a child made of echoes",
                    "the house beneath the house",
                    "an unseen guest",
                    "the lantern with a blue heart",
                    "a sleepy constellation",
                    "the key that lost its lock",
                    "the shadow at the table"
                }
            },
            {
                "verb", new[]
                {
                    "listens",
                    "waits",
                    "remembers",
                    "dreams",
                    "counts the rain",
                    "keeps watch",
                    "holds its breath",
                    "listens for footsteps",
                    "forgets the morning",
                    "wanders in circles",
                    "waits for the tide",
                    "sleeps with one eye open",
                    "learns your footsteps",
                    "turns toward the dark"
                }
            },
            {
                "transitive_verb", new[]
                {
                    "carries",
                    "hides",
                    "keeps",
                    "follows",
                    "watches",
                    "opens",
                    "folds",
                    "names",
                    "holds",
                    "forgets",
                    "gathers",
                    "guards",
                    "borrows",
                    "finds"
                }
            },
            {
                "plural_subject", new[]
                {
                    "the old keys",
                    "three pale moths",
                    "the sleeping houses",
                    "a thousand small echoes",
                    "the nameless travelers",
                    "the windows in the wall",
                    "the lost lights",
                    "the silent clocks"
                }
            },
            {
                "plural_verb", new[]
                {
                    "listen",
                    "wait",
                    "remember",
                    "dream",
                    "count the rain",
                    "keep watch",
                    "wander in circles",
                    "turn toward the dark"
                }
            },
            {
                "detail", new[]
                {
                    "A silver echo",
                    "Dust without a name",
                    "A small blue light",
                    "Someone's forgotten song",
                    "A ribbon of cold air",
                    "The hush after thunder",
                    "A letter with no address",
                    "The last note of a song",
                    "A handful of pale sparks",
                    "The scent of wet stone",
                    "A whisper from upstairs",
                    "The shape of a distant shore"
                }
            },
            {
                "object", new[]
                {
                    "the locked door",
                    "a cold stair",
                    "the empty cup",
                    "a map with no edges",
                    "the rusted key",
                    "a glass full of moonlight",
                    "the coat left on the stairs",
                    "a photograph turned to stone",
                    "the clock without hands",
                    "a letter sealed with dust",
                    "the last orange",
                    "a compass pointing inward",
                    "the chair facing the wall",
                    "a small boat made of tin"
                }
            },
            {
                "adjective", new[]
                {
                    "hollow",
                    "patient",
                    "distant",
                    "amber",
                    "sleeping",
                    "restless",
                    "winter-pale",
                    "unfamiliar",
                    "tender",
                    "forgotten",
                    "crooked",
                    "weightless",
                    "salt-stained",
                    "starless",
                    "whispering",
                    "half-remembered"
                }
            },
            {
                "thing", new[]
                {
                    "lantern",
                    "key",
                    "window",
                    "bell",
                    "small moon",
                    "paper boat",
                    "blue thread",
                    "empty nest",
                    "silver cup",
                    "lost glove",
                    "stone bird",
                    "pocket watch",
                    "wildflower",
                    "glass feather",
                    "little flame",
                    "folded map"
                }
            },
            {
                "time", new[]
                {
                    "midnight",
                    "the hour before dawn",
                    "the longest afternoon",
                    "the minute after the rain",
                    "the last day of winter",
                    "a time no clock remembers",
                    "the pause between footsteps",
                    "the evening without stars"
                }
            },
            {
                "color", new[]
                {
                    "blue",
                    "amber",
                    "silver",
                    "violet",
                    "copper",
                    "pale green",
                    "rust-red",
                    "moon-white",
                    "smoke-gray",
                    "soft gold"
                }
            },
            {
                "scent", new[]
                {
                    "wet stone",
                    "burnt sugar",
                    "old paper",
                    "cold iron",
                    "wild mint",
                    "woodsmoke",
                    "distant snow",
                    "apples and dust"
                }
            },
            {
                "weather", new[]
                {
                    "The rain",
                    "A small storm",
                    "The wind",
                    "A forgotten snowfall",
                    "The distant thunder",
                    "The weather from another year"
                }
            },
            {
                "sound", new[]
                {
                    "a bell ringing underwater",
                    "the creak of a ship",
                    "a song from the next room",
                    "the scrape of a chair",
                    "a train that never arrives",
                    "the hush of falling snow",
                    "a kettle beginning to sing",
                    "your name spoken softly"
                }
            },
            {
                "something", new[]
                {
                    "one small light",
                    "your oldest name",
                    "a little warmth",
                    "the sound of home",
                    "a pocketful of rain",
                    "the promise you misplaced",
                    "a song with no ending",
                    "the shape of a familiar face",
                    "the first snow of the year",
                    "a secret too old to keep",
                    "the road you did not take",
                    "a room inside a memory",
                    "the taste of summer",
                    "a handful of quiet",
                    "the last page of a story",
                    "a key that fits no lock"
                }
            },
            {
                "closing", new[]
                {
                    "not every silence is empty",
                    "the way back will remember you",
                    "morning is only another door",
                    "the dark has kept your place",
                    "some doors open inward",
                    "the dust knows your footsteps",
                    "all lost things arrive eventually",
                    "night is a room with no lock",
                    "the house is still listening",
                    "nothing forgotten is truly gone",
                    "every map begins as a question",
                    "the smallest light can outlast the dark",
                    "someone will remember this room",
                    "the road home is not always behind you",
                    "even stone can learn to dream",
                    "you were expected"
                }
            }
        };

    private static readonly Dictionary<string, int> SeedsByDoorId = new Dictionary<string, int>();
    private static readonly Dictionary<int, string> DoorIdsBySeed = new Dictionary<int, string>();

    public static string Write(string doorId)
    {
        if (string.IsNullOrWhiteSpace(doorId))
        {
            throw new ArgumentException("A stable door ID is required to write its poem.", nameof(doorId));
        }

        var random = new System.Random(SeedFor(doorId));
        return Expand("<poem>", random, 0);
    }

    public static int SeedFor(string doorId)
    {
        if (string.IsNullOrWhiteSpace(doorId))
        {
            throw new ArgumentException("A stable door ID is required to assign its seed.", nameof(doorId));
        }

        if (SeedsByDoorId.TryGetValue(doorId, out int existingSeed))
        {
            return existingSeed;
        }

        int seed = StableHash(doorId);
        while (DoorIdsBySeed.TryGetValue(seed, out string existingDoorId)
            && !string.Equals(existingDoorId, doorId, StringComparison.Ordinal))
        {
            seed = unchecked(seed + 1);
        }

        SeedsByDoorId.Add(doorId, seed);
        DoorIdsBySeed[seed] = doorId;
        return seed;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSeeds()
    {
        SeedsByDoorId.Clear();
        DoorIdsBySeed.Clear();
    }

    private static int StableHash(string value)
    {
        unchecked
        {
            uint hash = 2166136261;
            for (int i = 0; i < value.Length; i++)
            {
                hash ^= value[i];
                hash *= 16777619;
            }

            return (int)hash;
        }
    }

    private static string Expand(string text, System.Random random, int depth)
    {
        if (depth >= MaximumExpansionDepth)
        {
            return text;
        }

        return SymbolPattern.Replace(text, match =>
        {
            string symbol = match.Groups[1].Value;
            if (!Grammar.TryGetValue(symbol, out string[] alternatives) || alternatives.Length == 0)
            {
                return match.Value;
            }

            string production = alternatives[random.Next(alternatives.Length)];
            return Expand(production, random, depth + 1);
        });
    }
}
