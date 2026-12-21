using System;
using UnityEngine;

namespace SVESimulator
{
    public static class SVEProperties
    {
        public enum GamePhase { Setup, Start, Main, End }

        public enum Counters
        {
            Stack = 10,
            Spell = 11,
            Prayer = 12,
            Fable = 13,
            Soul = 14,
            Lightning = 15,
            Grace = 16,
            Calamity = 17,
            Mana = 18,
            Dormancy = 19,
            Seasonal = 20,
            DivineWater = 21,
            FightingSpirit = 22,
            Arrow = 23,
            Gigabyte = 24,
            Curse = 25,
            Fusion = 26,
            Pain = 27,
            Reversal = 28,
            Passion = 29,
            Bunclie = 30,
            Battery = 31,
        }

        public enum SVEEffectTarget
        {
            Self,
            SelfFromHand,
            SelfFromEx,
            Leader,
            AllPlayerCards,
            AllPlayerCardsEx,
            AllPlayerCardsFieldAndEx,
            AllPlayerCardsAndLeader,
            TargetPlayerCard,
            TargetPlayerCardOrLeader,
            TargetPlayerCardEx,
            TargetPlayerCardFieldOrEx,
            TargetPlayerCardHand,
            TargetPlayerCardHandOrEx,
            TriggerCard,

            Opponent,
            OpponentLeader,
            AllOpponentCards,
            AllOpponentCardsEx,
            AllOpponentCardsFieldAndEx,
            AllOpponentCardsAndLeader,
            TargetOpponentCard,
            TargetOpponentCardsDivided,
            TargetOpponentCardOrLeader,
            TargetOpponentCardEx,

            AllCards,
            AllCardsExArea,
            TargetCard,
            TargetCardEx,
            MultiTargetMode,

            AllPlayers,
            AllLeaders
        }

        public enum TokenCreationOption
        {
            Field = 0,
            ExArea = 1,
            FieldOverflowToEx = 2,
            ChooseForEachFieldOrEx = 3
        }

        public enum StatBoostType { Attack, Defense, AttackDefense, Cost, EvolveCost, MaxPlayPoint, PlayPoint, EvolvePoint }
        public enum PassiveDuration  { WhileOnField, PlayerTurn, OpponentTurn, EndOfTurn, EndOfNextTurn }

        [Flags]
        public enum StatModifierType
        {
            StatChange = 1,
            Damage = 2,
            CombatDamage = 6,
            AbilityDamage = 10,
            OnEvolveCarryOver = 16,
        }

        public static Quaternion CardFaceUpRotation = Quaternion.Euler(0f, 0f, 0f);
        public static Quaternion CardFaceDownRotation = Quaternion.Euler(0f, 0f, 180f);
        public static Quaternion OpponentCardRotation = Quaternion.Euler(0f, 180f, 0f);
        public static Quaternion CardEngagedRotation = Quaternion.Euler(0f, 90f, 0f);

        public const int StartingHandSize = 4;
        public const int MaxHandSize = 7;
        public const int MaxPlayPointsAmount = 10;
        public const float CardThickness = 0.05f;

        // ------------------------------

        public static class Zones
        {
            public const string Hand = "Hand";
            public const string Deck = "Deck";
            public const string Field = "Field";
            public const string ExArea = "EX Area";
            public const string Cemetery = "Cemetery";
            public const string EvolveDeck = "Evolve Deck";
            public const string Banished = "Banished";
            public const string Leader = "Leader";
            public const string Resolution = "Resolution";
        }

        public static class ZoneIds
        {
            public const int Hand = 6;
            public const int Deck = 2;
            public const int Field = 0;
            public const int ExArea = 1;
            public const int Cemetery = 3;
            public const int EvolveDeck = 4;
            public const int Banished = 5;
            public const int Leader = 22;
            public const int Resolution = 21;
        }

        public static class PlayerStats
        {
            public const string Defense = "Defense";
            public const string MaxPlayPoints = "Max Play Points";
            public const string PlayPoints = "Play Points";
            public const string EvolutionPoints = "Evolution Points";
            public const string SuperEvolutionPoints = "Super Evolution Points";
            public const string MinusNextLeaderDamage = "Minus Next Leader Damage";
        }

        public static class CardTypes
        {
            public const string Follower = "Follower";
            public const string EvolvedFollower = "Evolved Follower";
            public const string Spell = "Spell";
            public const string EvolvedSpell = "Evolved Spell";
            public const string Amulet = "Amulet";
            public const string Token = "Token";
            public const string Leader = "Leader";
            public const string AdvancedFollower = "Advanced Follower";
            public const string Crest = "Crest";
        }

        public static class CardStats
        {
            public const string Cost = "Cost";
            public const string Attack = "Attack";
            public const string Defense = "Defense";
            public const string EvolveCost = "Evolve Cost";
            public const string Engaged = "Engaged";
            public const string AttachedCardInstanceIDs = "Attached Instance IDs";
            public const string FaceUp = "Face Up";
            public const string DamageTakenThisTurn = "Damage Taken This Turn";

            public const string ID = "ID";
            public const string ID_EN = "ID EN";
            public const string Class = "Class";
            public const string Name = "Name";
            public const string NameAlts = "Alternate Names";
            public const string Text = "Text";
            public const string Trait = "Trait";
            public const string Rarity = "Rarity";
            public const string Universe = "Universe";
        }

        public static class CardClass
        {
            public const string Forest = "Forestcraft";
            public const string Sword = "Swordcraft";
            public const string Rune = "Runecraft";
            public const string Dragon = "Dragoncraft";
            public const string Abyss = "Abysscraft";
            public const string Haven = "Havencraft";
            public const string Neutral = "Neutral";
        }

        public static class CardRarity
        {
            public const string Legendary = "Legendary";
            public const string Gold = "Gold";
            public const string Silver = "Silver";
            public const string Bronze = "Bronze";
            public const string Token = "Token";
        }

        public static class CardUniverse
        {
            public const string Umamusume = "Umamusume: Pretty Derby";
            public const string IdolmasterCG = "THE IDOLM@STER CINDERELLA GIRLS";
            public const string Vanguard = "Cardfight!! Vanguard";
            public const string PrincessConnect = "Princess Connect! Re: Dive";
        }

        public static class Keywords
        {
            public const string Ward = "Ward";
            public const string Storm = "Storm";
            public const string Rush = "Rush";
            public const string Intimidate = "Intimidate";
            public const string Assail = "Assail";
            public const string Drain = "Drain";
            public const string Bane = "Bane";
            public const string Aura = "Aura";

            public const string Quick = "Quick";
            public const string Evolve = "Evolve";
            public const string EarthRite = "EarthRite";
        }

        public static class PassiveAbilities
        {
            // Serve/Racing
            public const string Serve1 = "Serve1";
            public const string Serve2 = "Serve2";
            public const string Serve3 = "Serve3";
            public const string IsRacing = "IsRacing";

            // Passive Abilities
            public const string IgnoreWard = "IgnoreWard";
            public const string PutOnFieldEngaged = "PutOnFieldEngaged";
            public const string UseDefAsAtk = "UseDefAsAtk";
            public const string UseRuneFollowersForSpellchain = "UseRuneFollowersForSpellchain";
            public const string CantDestroyByAbilities = "CantDestroyByAbilities";
            public const string CannotAttack = "CannotAttack";
            public const string CannotAttackLeaders = "CannotAttackLeaders";
            public const string CannotUseAct = "CannotUseAct";
            public const string OpponentMustSelectAsTarget = "OpponentMustSelectAsTarget";
            public const string CannotPlayFromEx = "CannotPlayFromEx";
            public const string PlayerChooseAnyNumberOfOptions = "PlayerChooseAnyNumberOfOptions";
            public const string TriggerStartEndPhaseOnceMore = "TriggerStartEndPhaseOnceMore";
            public const string DoesNotRefreshAtStartPhase = "DoesNotRefreshAtStartPhase";
            public const string LostAllAbilities = "LostAllAbilities";

            // Plus Damage
            public const string Plus1Damage = "Plus1Damage";
            public const string Plus2Damage = "Plus2Damage";
            public const string Plus3Damage = "Plus3Damage";
            public const string Plus4Damage = "Plus4Damage";

            // Damage Reduction
            public const string DamageReduction1 = "DamageReduction1";
            public const string DamageReductionAbilities1 = "DamageReductionAbilities1";
            public const string DamageCap1 = "DamageCap1";
            public const string DamageCap2 = "DamageCap2";
            public const string DamageCap3 = "DamageCap3";

            // Take Reduced/Increased Damage
            public const string TakeReducedDamage1 = "TakeReducedDamage1";
            public const string TakeIncreasedDamage1 = "TakeIncreasedDamage1";

            // Other Damage Mods
            public const string CannotDealDamage = "CannotDealDamage";
            public const string DoesNotTakeDamage = "DoesNotTakeDamage";
            public const string DoesNotTakeCombatDamage = "DoesNotTakeCombatDamage";
            public const string DoesNotTakeAbilityDamage = "DoesNotTakeAbilityDamage";
            public const string DoubleCombatDamage = "DoubleCombatDamage";
            public const string DoubleLeaderDamage = "DoubleLeaderDamage";
        }

        public enum DamageModifier
        {
            PlusDamage = 2,
            DamageReduction = 3,
            DamageReductionAbilities = 4,
            DamageCap = 5,
            TakeReducedDamage = 6,
            TakeIncreasedDamage = 7
        }

        public static class MetadataKeys
        {
            public const string SourceCardInstanceId = "SourceCardInstanceId";
            public const string SourceCardZone = "SourceCardZone";
        }
    }
}
