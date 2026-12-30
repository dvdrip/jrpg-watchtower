using System.Collections.Frozen;

namespace JrpgWatchtower.Infrastructure.Steam;

// How a game plays, looked up by hand where its Steam page doesn't say.
// Numbers and sources only: no character names or story, here or in the comments. The linked pages can have spoilers.
public sealed record CheckedGame(string? PartySize, string Source)
{
    public const string Solo = "Solo";

    // Null when no source answers it.
    public bool? HasRecruiting { get; init; }

    // Everyone you can have in the whole game, your own character included.
    public string? RecruitCount { get; init; }

    // A total the publisher doesn't advertise can give away that more characters join later.
    public bool IsRecruitCountSpoiler { get; init; }

    public bool? HasTownBuilding { get; init; }

    public static readonly FrozenDictionary<int, CheckedGame> BySteamAppId =
        new Dictionary<int, CheckedGame>
        {
            // Final Fantasy
            [1173770] = new("4 members", "https://en.wikipedia.org/wiki/Final_Fantasy_(video_game)")
            {
                HasRecruiting = false
            },
            // Final Fantasy III
            [1173790] = new("4 members", "https://en.wikipedia.org/wiki/Final_Fantasy_III")
            {
                HasRecruiting = false
            },
            // Final Fantasy IV
            [1173800] = new("Up to 5 members", "https://en.wikipedia.org/wiki/Final_Fantasy_IV")
            {
                HasRecruiting = false
            },
            // Final Fantasy V
            [1173810] = new("4 members", "https://en.wikipedia.org/wiki/Final_Fantasy_V")
            {
                HasRecruiting = false
            },
            // Final Fantasy VI
            [1173820] = new("4 active", "https://finalfantasy.fandom.com/wiki/Final_Fantasy_VI")
            {
                HasRecruiting = true,
                RecruitCount = "14",
                IsRecruitCountSpoiler = true
            },
            // Final Fantasy VII Remake Intergrade
            [1462040] = new("Up to 3 members", "https://finalfantasy.fandom.com/wiki/Tactical_Mode")
            {
                HasRecruiting = false
            },
            // Final Fantasy X/X-2
            [359870] = new("3 active", "https://en.wikipedia.org/wiki/Final_Fantasy_X")
            {
                HasRecruiting = false
            },
            // Final Fantasy XII
            [595520] = new("3 active", "https://en.wikipedia.org/wiki/Final_Fantasy_XII")
            {
                HasRecruiting = false
            },
            // Crisis Core Reunion
            [1608070] = new(Solo, "https://comicbook.com/gaming/news/crisis-core-final-fantasy-vii-reunion-review")
            {
                HasRecruiting = false
            },
            // Bravely Default
            [2833580] = new("4 members", "https://www.nintendo-insider.com/bravely-default-flying-fairy-hd-remaster-review/")
            {
                HasRecruiting = false,
                HasTownBuilding = true
            },
            // Dragon Quest VII Reimagined
            [2499860] = new("4 active", "https://game8.co/games/Dragon-Quest-7-Reimagined/archives/577294")
            {
                HasRecruiting = false,
                HasTownBuilding = false
            },
            // Dragon Quest XI S
            [1295510] = new("4 active", "https://gameinformer.com/review/dragon-quest-xi-echoes-of-an-elusive-age/relying-on-the-past")
            {
                HasRecruiting = false
            },
            // Tales of Arise
            [740130] = new("4 active", "https://www.rpgfan.com/review/tales-of-arise/")
            {
                HasRecruiting = false
            },
            // Tales of Graces f
            [2530980] = new("4 active", "https://www.nintendolife.com/reviews/nintendo-switch/tales-of-graces-f-remastered")
            {
                HasRecruiting = false
            },
            // Tales of Eternia
            [3470960] = new("4 active", "https://en.wikipedia.org/wiki/Tales_of_Eternia")
            {
                HasRecruiting = true,
                RecruitCount = "6",
                IsRecruitCountSpoiler = true
            },
            // Metaphor: ReFantazio
            [2679460] = new("4 active", "https://nichegamer.com/metaphor-refantazio-battle-system-party-more/")
            {
                HasRecruiting = false
            },
            // Octopath Traveler
            [921570] = new("4 active", "https://kotaku.com/how-octopath-travelers-structure-actually-works-1827478495")
            {
                HasRecruiting = true,
                RecruitCount = "8"
            },
            // Romancing SaGa 3
            [4214960] = new("5 active", "https://www.invenglobal.com/articles/26253/original-charm-preserved-visuals-overhauled-romancing-saga-3-destinies-united")
            {
                HasRecruiting = true,
                RecruitCount = "20+"
            },
            // Suikoden I&II
            [1932640] = new("6 active", "https://www.pcgamer.com/games/rpg/suikoden-1-and-2-hd-remaster-review")
            {
                HasRecruiting = true,
                RecruitCount = "108",
                HasTownBuilding = true
            },
            // Suikoden STAR LEAP
            [3668850] = new("6 active", "https://www.konami.com/games/suikoden/star_leap/eu/en/system/battle")
            {
                HasRecruiting = true,
                RecruitCount = "108",
                HasTownBuilding = true
            },
            // Trails in the Sky
            [251150] = new("Up to 4 members", "https://www.rpgfan.com/review/the-legend-of-heroes-trails-in-the-sky-fc/"),
            // Trails in the Sky 1st Chapter
            [3375780] = new("Up to 4 members", "https://www.rpgsite.net/preview/18217-trails-in-sky-1st-chapter-type-remake-id-never-dared-to-hope-for"),
            // Trails in the Sky 2nd Chapter
            [4225980] = new("4 active", "https://www.theouterhaven.net/trails-in-the-sky-2nd-chapter-review-trails-at-its-peak/"),
            // Trails of Cold Steel
            [538680] = new("4 active", "https://www.rpgsite.net/review/4701-the-legend-of-heroes-trails-of-cold-steel-review"),
            // Ys VIII
            [579180] = new("3 active", "https://www.rpgsite.net/review/5995-ys-viii-lacrimosa-of-dana-review")
            {
                HasTownBuilding = true
            },
            // Ys IX
            [1351630] = new("3 active", "https://www.rpgfan.com/review/ys-ix-monstrum-nox-2/"),
            // Sea of Stars
            [1244090] = new("3 active", "https://en.wikipedia.org/wiki/Sea_of_Stars")
            {
                HasTownBuilding = true
            },
            // Chained Echoes
            [1229240] = new("4 active", "https://rpgfan.com/review/chained-echoes")
            {
                HasRecruiting = true,
                HasTownBuilding = true
            },
            // Small Saga
            [1320140] = new("4 members", "https://www.rpgsite.net/review/15160-small-saga-review"),
            // Pillars of Eternity
            [291650] = new("6 active", "https://en.wikipedia.org/wiki/Pillars_of_Eternity")
            {
                HasRecruiting = true,
                HasTownBuilding = true
            },
            // Tyranny
            [362960] = new("4 active", "https://www.rpgsite.net/review/5073-tyranny-review")
            {
                HasRecruiting = true,
                RecruitCount = "7",
                IsRecruitCountSpoiler = true,
                HasTownBuilding = true
            },
            // Baldur's Gate
            [228280] = new("6 active", "https://en.wikipedia.org/wiki/Baldur%27s_Gate_(video_game)")
            {
                HasRecruiting = true
            },
            // Baldur's Gate II
            [257350] = new("6 active", "https://en.wikipedia.org/wiki/Baldur%27s_Gate_II:_Shadows_of_Amn")
            {
                HasRecruiting = true
            },
            // Dragon Age: Origins
            [47810] = new("4 active", "https://gamepressure.com/dragonageorigins/world-atlas-followers-introduction/z02275")
            {
                HasRecruiting = true,
                RecruitCount = "11",
                IsRecruitCountSpoiler = true
            },
            // Ruined King
            [1276790] = new("3 active", "https://news.xbox.com/en-us/?p=161829"),
            // NEO: The World Ends with You
            [1647550] = new("Up to 6 members", "https://nintendoeverything.com/?p=720930"),
            // Blightstone
            [2832280] = new("Up to 4 members", "https://checkpointgaming.net/features/2026/01/blightstone-early-access-preview-off-grid/")
            {
                HasRecruiting = true
            },
            // .hack//G.U. Last Recode
            [525480] = new("3 active", "https://en.wikipedia.org/wiki/.hack//G.U."),
            // Atelier Sophie DX
            [1502970] = new("4 active", "https://atelier.wiki.gg/wiki/Atelier_Sophie"),
            // Black Myth: Wukong
            [2358720] = new(Solo, "https://www.rpgfan.com/review/black-myth-wukong/")
            {
                HasRecruiting = false
            },
            // Bug Fables
            [1082710] = new("3 members", "https://www.thegamer.com/bug-fables-review-pc/")
            {
                HasRecruiting = false
            },
            // Dragon Ball Z: Kakarot
            [851850] = new("3 active", "https://www.playstation.com/en-gb/editorial/everything-you-need-to-know-about-dragon-ball-z-kakarot/"),
            // God of War Ragnarok
            [2322010] = new("You + 1", "https://en.wikipedia.org/wiki/God_of_War_Ragnar%C3%B6k"),
            // Icewind Dale
            [321800] = new("Up to 6 members", "https://store.steampowered.com/app/321800")
            {
                HasRecruiting = false
            },
            // Kingdom Hearts 1.5+2.5
            [2552430] = new("3 active", "https://www.khwiki.com/Party"),
            // Kingdom Hearts III
            [2552450] = new("Up to 5 members", "https://en.wikipedia.org/wiki/Kingdom_Hearts_III"),
            // Shadow of Mordor
            [241930] = new(Solo, "https://www.gamerguides.com/shadow-of-mordor/guide/walkthrough/questing-nurn/the-power-of-the-wraith")
            {
                HasRecruiting = true
            },
            // Shadow of War
            [356190] = new(Solo, "https://wbgamessupport.wbgames.com/hc/en-us/articles/360001099008-Orc-Follower-FAQ")
            {
                HasRecruiting = true,
                HasTownBuilding = true
            },
            // Monster Hunter Stories
            [2356560] = new("You + 1", "https://rpgamer.com/review/monster-hunter-stories-review/")
            {
                HasRecruiting = true
            },
            // Neverwinter Nights
            [704450] = new("Up to 3 members", "https://www.ludo.guide/guide/neverwinter/henchmen")
            {
                HasRecruiting = true
            },
            // Rise of the Third Power
            [698700] = new("3 active", "https://www.rpgfan.com/review/rise-of-the-third-power/"),
            // Solasta
            [1096530] = new("4 members", "https://solasta-game.com"),
            // Trials of Mana
            [924980] = new("3 members", "https://www.windowscentral.com/trials-mana-everything-you-need-know")
            {
                HasRecruiting = false
            },
            // WitchSpring R
            [1958220] = new(null, "https://www.rpgfan.com/review/witchspring-r/")
            {
                HasRecruiting = true
            },
            // Arknights: Endfield
            [4732690] = new("4 active", "https://endfield.wiki.gg/wiki/Operator")
            {
                HasRecruiting = true,
                HasTownBuilding = true
            },
            // Dragon's Dogma: Dark Arisen
            [367500] = new("You + 3", "https://gamerguides.com/dragons-dogma-dark-arisen/guide/gameplay-information/pawns")
            {
                HasRecruiting = true
            },
            // Dragon's Dogma 2: Dark Arisen Expansion
            [2593290] = new("You + 3", "https://www.pcgamer.com/games/rpg/dragons-dogma-2-pawns")
            {
                HasRecruiting = true
            }
        }.ToFrozenDictionary();
}
