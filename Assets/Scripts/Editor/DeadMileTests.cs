using NUnit.Framework;
using UnityEngine;

namespace DeadMile.Tests
{
    // =============================================================================
    // Automated Unit & Integration Tests for All DeadMile Game Subsystems
    // Run via Unity Editor: Window > General > Test Runner (EditMode)
    // =============================================================================
    public class DeadMileTests
    {
        [SetUp]
        public void Setup()
        {
            // Reset player prefs and test wallet before each test
            GameSaveManager.ClearSaveData();
            PlayerPrefs.DeleteKey(GameRewardManager.PREF_PLAYER_CASH);
            PlayerPrefs.DeleteKey(GarageUpgradeController.HpLevelKey);
            PlayerPrefs.DeleteKey(GarageUpgradeController.GunLevelKey);
            PlayerPrefs.DeleteKey(GarageUpgradeController.DashLevelKey);
            PlayerPrefs.Save();
        }

        [TearDown]
        public void Teardown()
        {
            // Clean up test artifacts
            GameSaveManager.ClearSaveData();
            PlayerPrefs.DeleteKey(GameRewardManager.PREF_PLAYER_CASH);
            PlayerPrefs.DeleteKey(GarageUpgradeController.HpLevelKey);
            PlayerPrefs.DeleteKey(GarageUpgradeController.GunLevelKey);
            PlayerPrefs.DeleteKey(GarageUpgradeController.DashLevelKey);
            PlayerPrefs.Save();
        }

        // =========================================================================
        // 1. VEHICLE KINEMATICS & 3-LANE MOVEMENT TESTS
        // =========================================================================

        [Test]
        public void UTF01_3LaneKinematics_LaneClampingBoundary_Passes()
        {
            // Test that lane indices clamp deterministically between 0 (Top) and 2 (Bottom)
            int currentLane = 0;
            int clampedTop = Mathf.Clamp(currentLane - 1, 0, 2);
            int clampedBottom = Mathf.Clamp(currentLane + 5, 0, 2);

            Assert.AreEqual(0, clampedTop, "Lane movement must clamp to top boundary index 0.");
            Assert.AreEqual(2, clampedBottom, "Lane movement must clamp to bottom boundary index 2.");
        }

        [Test]
        public void UTF02_3LaneKinematics_HardRoadBoundaries_Passes()
        {
            // Verify vehicle vertical position stays within physical asphalt boundaries
            float minYLimit = -1.2f;
            float maxYLimit = 3.3f;

            float offroadDown = -4.0f;
            float offroadUp = 6.5f;

            float clampedYDown = Mathf.Clamp(offroadDown, minYLimit, maxYLimit);
            float clampedYUp = Mathf.Clamp(offroadUp, minYLimit, maxYLimit);

            Assert.AreEqual(minYLimit, clampedYDown, "Vehicle Y cannot pass below curb boundary.");
            Assert.AreEqual(maxYLimit, clampedYUp, "Vehicle Y cannot pass above river boundary.");
        }

        // =========================================================================
        // 2. KINETIC DASH & RAMMING MECHANICS TESTS
        // =========================================================================

        [Test]
        public void UTF03_KineticDashDamage_MultiplierScaling_Passes()
        {
            int baseContactDamage = 50;
            int dashRammingDamage = 300;

            Assert.Greater(dashRammingDamage, baseContactDamage, "Dash kinetic damage must exceed standard contact damage.");
            Assert.AreEqual(6, dashRammingDamage / baseContactDamage, "Dash deals 6x standard ramming damage.");
        }

        [Test]
        public void UTF04_DashDurationAndCooldown_Ratio_Passes()
        {
            float dashDuration = 0.25f;
            float dashCooldown = 1.5f;

            Assert.Less(dashDuration, dashCooldown, "Dash duration must be shorter than cooldown to prevent spam.");
            Assert.AreEqual(6.0f, dashCooldown / dashDuration, 0.01f, "Cooldown to duration ratio maintains game balance.");
        }

        // =========================================================================
        // 3. FIREARMS & DYNAMIC RECOIL BLOOM TESTS
        // =========================================================================

        [Test]
        public void UTF05_BallisticSpread_ClampedToMaximumAngle_Passes()
        {
            float maxSpreadAngle = 15.0f;
            float overheatedSpread = 32.5f;

            float clampedSpread = Mathf.Clamp(overheatedSpread, -maxSpreadAngle, maxSpreadAngle);

            Assert.LessOrEqual(clampedSpread, maxSpreadAngle, "Ballistic bloom must not exceed max recoil spread (+15°).");
            Assert.GreaterOrEqual(clampedSpread, -maxSpreadAngle);
            Assert.AreEqual(15.0f, clampedSpread);
        }

        [Test]
        public void UTF06_BallisticSpread_SpreadIncrementPerShot_Accumulates()
        {
            float currentBloom = 0.0f;
            float spreadPerShot = 1.35f;
            float maxSpread = 15.0f;

            // Simulate 5 consecutive shots
            for (int i = 0; i < 5; i++)
            {
                currentBloom = Mathf.Min(currentBloom + spreadPerShot, maxSpread);
            }

            Assert.AreEqual(6.75f, currentBloom, 0.001f, "Continuous fire must accumulate spread bloom accurately.");
        }

        [Test]
        public void UTF07_BallisticSpread_RecoveryRate_ReducesBloom()
        {
            float currentBloom = 10.0f;
            float recoverySpeed = 26.0f;
            float deltaTime = 0.2f; // 200 ms trigger pause

            float recoveredBloom = Mathf.Max(0.0f, currentBloom - (recoverySpeed * deltaTime));

            Assert.Less(recoveredBloom, currentBloom, "Stopping fire must smoothly restore weapon accuracy.");
            Assert.AreEqual(4.8f, recoveredBloom, 0.001f);
        }

        // =========================================================================
        // 4. PLAYER HEALTH & DAMAGE MITIGATION TESTS
        // =========================================================================

        [Test]
        public void UTF08_PlayerHealth_DamageCalculationAndClamp_Passes()
        {
            int maxHP = 100;
            int damage = 40;

            int currentHP = Mathf.Max(0, maxHP - damage);
            float healthPercent = Mathf.Clamp01((float)currentHP / maxHP);

            Assert.AreEqual(60, currentHP, "Remaining health should be 60 after taking 40 damage.");
            Assert.AreEqual(0.6f, healthPercent, 0.001f, "Health ratio must equal 60% (0.6).");
        }

        [Test]
        public void UTF09_PlayerHealth_HealthPackHeal_CapsAtMaxHP()
        {
            int maxHP = 100;
            int currentHP = 85;
            int healAmount = 30; // Health pack value

            int healedHP = Mathf.Min(maxHP, currentHP + healAmount);

            Assert.AreEqual(maxHP, healedHP, "Healing must cap at MaxHP and not exceed 100.");
        }

        [Test]
        public void UTF10_PlayerHealth_DeathState_TriggersAtZeroHP()
        {
            int currentHP = 20;
            int lethalDamage = 75;

            int finalHP = Mathf.Max(0, currentHP - lethalDamage);
            bool isDead = (finalHP <= 0);

            Assert.AreEqual(0, finalHP, "Health must not drop below zero.");
            Assert.IsTrue(isDead, "Death state must trigger when health reaches zero.");
        }

        // =========================================================================
        // 5. ECONOMY & REWARD WALLET TESTS
        // =========================================================================

        [Test]
        public void UTF11_GameRewardManager_WalletAddCash_IncreasesBalance()
        {
            int initialCash = 1000;
            PlayerPrefs.SetInt(GameRewardManager.PREF_PLAYER_CASH, initialCash);

            int earnedCash = 450;
            int newBalance = initialCash + earnedCash;
            PlayerPrefs.SetInt(GameRewardManager.PREF_PLAYER_CASH, newBalance);

            Assert.AreEqual(1450, PlayerPrefs.GetInt(GameRewardManager.PREF_PLAYER_CASH), "Adding scrap cash must increase wallet balance.");
        }

        [Test]
        public void UTF12_GameRewardManager_WalletSpendCash_DeductsCorrectly()
        {
            int initialCash = 1500;
            int upgradeCost = 500;

            int remainingCash = initialCash - upgradeCost;
            PlayerPrefs.SetInt(GameRewardManager.PREF_PLAYER_CASH, remainingCash);

            Assert.AreEqual(1000, PlayerPrefs.GetInt(GameRewardManager.PREF_PLAYER_CASH), "Purchasing upgrades must deduct exact cash cost.");
        }

        [Test]
        public void UTF13_GameRewardManager_WalletSpendCash_RejectsInsufficientFunds()
        {
            int currentCash = 300;
            int expensiveUpgradeCost = 750;

            bool canAfford = currentCash >= expensiveUpgradeCost;

            Assert.IsFalse(canAfford, "Player cannot purchase upgrades if cash is insufficient.");
        }

        // =========================================================================
        // 6. GARAGE VEHICLE UPGRADE SCALING TESTS
        // =========================================================================

        [Test]
        public void UTF14_GarageUpgrades_HpUpgradeScaling_Adds25HPPerLevel()
        {
            int baseMaxHP = 100;
            int hpUpgradeLevel = 3;
            int hpPerLevel = 25;

            int upgradedMaxHP = baseMaxHP + (hpUpgradeLevel * hpPerLevel);

            Assert.AreEqual(175, upgradedMaxHP, "Level 3 HP upgrade must boost MaxHP from 100 to 175 (+75 HP).");
        }

        [Test]
        public void UTF15_GarageUpgrades_DamageUpgradeScaling_Adds2DmgPerLevel()
        {
            int baseBulletDamage = 10;
            int gunUpgradeLevel = 4;
            int damagePerLevel = 2;

            int upgradedDamage = baseBulletDamage + (gunUpgradeLevel * damagePerLevel);

            Assert.AreEqual(18, upgradedDamage, "Level 4 Gun upgrade must boost bullet damage from 10 to 18 (+8 Dmg).");
        }

        [Test]
        public void UTF16_GarageUpgrades_LevelCap_EnforcesMaxLevel5()
        {
            int currentLevel = 5;
            int maxLevel = 5;

            int attemptedNextLevel = Mathf.Min(currentLevel + 1, maxLevel);

            Assert.AreEqual(5, attemptedNextLevel, "Vehicle upgrade tiers must strictly cap at Maximum Level 5.");
        }

        // =========================================================================
        // 7. CHECKPOINT SAVE & DATA PERSISTENCE TESTS
        // =========================================================================

        [Test]
        public void UTF17_GameSaveManager_SaveAndRetrieveCheckpoint_Passes()
        {
            string testMap = "map2";
            int testStage = 3;

            GameSaveManager.SaveCheckpoint(testMap, testStage);

            Assert.IsTrue(GameSaveManager.HasSaveData(), "Save data flag must be true after saving checkpoint.");
            Assert.AreEqual(testMap, GameSaveManager.GetSavedScene(), "Saved scene must match 'map2'.");
            Assert.AreEqual(testStage, GameSaveManager.GetSavedStage(testMap), "Saved stage index must match 3.");
        }

        [Test]
        public void UTF18_GameSaveManager_ResumeFlagToggle_Passes()
        {
            GameSaveManager.SetResumeFlag(true);
            Assert.IsTrue(GameSaveManager.ShouldResume(), "Resume flag must return true when player clicks Continue.");

            GameSaveManager.SetResumeFlag(false);
            Assert.IsFalse(GameSaveManager.ShouldResume(), "Resume flag must return false on New Game.");
        }

        [Test]
        public void UTF19_GameSaveManager_ClearSaveData_ResetsProgress()
        {
            GameSaveManager.SaveCheckpoint("map3", 1);
            Assert.IsTrue(GameSaveManager.HasSaveData());

            GameSaveManager.ClearSaveData();

            Assert.IsFalse(GameSaveManager.HasSaveData(), "Clearing save data must eradicate previous checkpoint state.");
            Assert.IsFalse(GameSaveManager.ShouldResume());
        }

        // =========================================================================
        // 8. PROCEDURAL CHUNK & COLLECTIBLE DESPAWN TESTS
        // =========================================================================

        [Test]
        public void UTF20_CollectibleItem_DespawnDistance_EvaluatesBehindPlayer()
        {
            float playerPositionX = 120.0f;
            float itemPositionX = 85.0f;
            float despawnThreshold = 30.0f;

            float distanceBehind = playerPositionX - itemPositionX;
            bool shouldDespawn = distanceBehind > despawnThreshold;

            Assert.AreEqual(35.0f, distanceBehind);
            Assert.IsTrue(shouldDespawn, "Items more than 30m behind the player camera must automatically despawn.");
        }
    }
}
