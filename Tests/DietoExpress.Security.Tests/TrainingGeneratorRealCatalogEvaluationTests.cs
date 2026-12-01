using System.Net.Http;
using System.Text.Json;
using Anguloso.Server.Logica;
using Anguloso.Server.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Xunit;
using Xunit.Abstractions;

namespace DietoExpress.Security.Tests;

/// <summary>
/// Runs the production RepDB import and auto-curation pipeline in an isolated PostgreSQL schema,
/// then evaluates the generator against the actual approved candidate set rather than a small fixture.
/// </summary>
public sealed class TrainingGeneratorRealCatalogEvaluationTests
{
    private readonly ITestOutputHelper _output;

    public TrainingGeneratorRealCatalogEvaluationTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public async Task AutoCuratedRepDbCatalogGeneratesAcrossTheSupportedSplitMatrix()
    {
        var baseConnectionString = Environment.GetEnvironmentVariable("DIETOEXPRESS_IDEMPOTENCY_TEST_CONNECTION");
        if (string.IsNullOrWhiteSpace(baseConnectionString))
        {
            _output.WriteLine("Real RepDB catalog audit skipped: PostgreSQL integration connection is not configured.");
            return;
        }

        const string schema = "training_generator_real_catalog_audit";
        await using (var admin = new NpgsqlConnection(baseConnectionString))
        {
            await admin.OpenAsync();
            await using var createSchema = new NpgsqlCommand(
                $"DROP SCHEMA IF EXISTS {schema} CASCADE; CREATE SCHEMA {schema};", admin);
            await createSchema.ExecuteNonQueryAsync();
        }

        var scenarioResults = new List<RealCatalogScenarioResult>();
        var priorityScenarioResults = new List<RealCatalogPriorityScenarioResult>();
        var catalogReviewExceptions = new List<RealCatalogReviewException>();
        var catalogImageMissingIds = new List<string>();
        var catalogSingleImageOnlyIds = new List<string>();
        ExerciseCatalogService.ExerciseCatalogReviewStats? reviewStats = null;
        IReadOnlyList<TrainingExerciseCandidate> candidates = Array.Empty<TrainingExerciseCandidate>();
        var candidateCount = 0;
        var generalFitnessCandidateCount = 0;
        IReadOnlyList<RealCatalogScenarioProfile> scenarioProfiles = Array.Empty<RealCatalogScenarioProfile>();
        IReadOnlyList<(IReadOnlyList<DayOfWeek> Days, TrainingProgramSplit Split)> supportedSplitDaySets =
            Array.Empty<(IReadOnlyList<DayOfWeek> Days, TrainingProgramSplit Split)>();
        var durationBudgets = new[] { 35, 60, 90 };
        var expectedScenarioCount = 0;
        try
        {
            var scopedConnectionString = new NpgsqlConnectionStringBuilder(baseConnectionString)
            {
                SearchPath = schema
            }.ConnectionString;

            await using var connection = new NpgsqlConnection(scopedConnectionString);
            await connection.OpenAsync();
            await using (var createMigrations = new NpgsqlCommand("""
                CREATE TABLE IF NOT EXISTS schema_migrations (
                    id VARCHAR(200) PRIMARY KEY,
                    applied_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
                );
                """, connection))
            {
                await createMigrations.ExecuteNonQueryAsync();
            }

            var options = new DbContextOptionsBuilder<angulosodbContext>()
                .UseNpgsql(scopedConnectionString)
                .Options;
            await using var context = new angulosodbContext(options);
            using var httpClient = new HttpClient { Timeout = TimeSpan.FromMinutes(2) };
            var catalogService = new ExerciseCatalogService(
                context,
                new FixedHttpClientFactory(httpClient),
                NullLogger<ExerciseCatalogService>.Instance);

            await catalogService.EnsureSeededAsync();

            // Simulate a database that already contains v2 automatic approvals without the
            // GeneralFitness goal, then verify the additive migration updates those rows safely.
            await using (var removeGoal = new NpgsqlCommand("""
                UPDATE exercise_catalog
                SET reviewed_suitable_goals = COALESCE(reviewed_suitable_goals, '[]'::jsonb) - 'GeneralFitness'
                WHERE source = 'repdb-free' AND owner_user_id IS NULL
                  AND review_status = 'approved' AND reviewed = TRUE
                  AND reviewed_by LIKE 'RepDB automatic metadata%'
                """, connection))
            {
                var changed = await removeGoal.ExecuteNonQueryAsync();
                Assert.True(changed >= 50, $"Expected at least 50 automatic RepDB approvals to migrate from the curated catalog, found {changed}.");
            }
            await using (var removeMarker = new NpgsqlCommand(
                "DELETE FROM schema_migrations WHERE id = 'exercise-catalog-repdb-general-fitness-goal-v1'", connection))
            {
                await removeMarker.ExecuteNonQueryAsync();
            }
            // Simulate an older automatic approval that still used the generic machine wildcard.
            await using (var genericMachines = new NpgsqlCommand("""
                UPDATE exercise_catalog
                SET reviewed_required_equipment = '["machine"]'::jsonb,
                    reviewed_by = 'RepDB automatic metadata v5'
                WHERE exercise_id = ANY(ARRAY[
                    'chest-press-machine', 'machine-shoulder-press', 'v-bar-lat-pulldown'
                ]::varchar[])
                  AND source = 'repdb-free' AND owner_user_id IS NULL
                  AND review_status = 'approved' AND reviewed = TRUE
                  AND reviewed_by LIKE 'RepDB automatic metadata%'
                """, connection))
            {
                Assert.Equal(3, await genericMachines.ExecuteNonQueryAsync());
            }
            await using (var removeMachineMarker = new NpgsqlCommand(
                "DELETE FROM schema_migrations WHERE id = 'exercise-catalog-repdb-specific-machine-equipment-v1'", connection))
            {
                await removeMachineMarker.ExecuteNonQueryAsync();
            }

            await catalogService.EnsureSeededAsync();
            reviewStats = await catalogService.GetReviewStatsAsync();
            candidates = await catalogService.LoadGeneratorCandidatesAsync(ownerUserId: 0);
            candidateCount = candidates.Count;

            Assert.DoesNotContain(candidates.SelectMany(candidate => candidate.RequiredEquipment),
                equipment => equipment.Equals("machine", StringComparison.OrdinalIgnoreCase));
            var specificMachineEquipment = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["assisted-pull-ups"] = "assisted-pull-up-machine",
                ["chest-press-machine"] = "chest-press-machine",
                ["chest-supported-machine-row"] = "chest-supported-row-machine",
                ["hip-abduction"] = "hip-abduction-machine",
                ["hip-adduction"] = "hip-adduction-machine",
                ["machine-back-extension"] = "back-extension-machine",
                ["machine-bicep-curl"] = "bicep-curl-machine",
                ["machine-calf-raise"] = "calf-raise-machine",
                ["machine-chest-fly"] = "chest-fly-machine",
                ["machine-reverse-fly"] = "reverse-fly-machine",
                ["machine-seated-crunch"] = "ab-crunch-machine",
                ["machine-shoulder-press"] = "shoulder-press-machine",
                ["pec-deck"] = "pec-deck-machine",
                ["plate-loaded-glute-drive"] = "glute-drive-machine",
                ["seated-calf-raise"] = "seated-calf-raise-machine",
                ["single-arm-plate-loaded-lateral-raise"] = "plate-loaded-lateral-raise-machine",
                ["standing-calf-raise"] = "standing-calf-raise-machine",
                ["v-bar-lat-pulldown"] = "lat-pulldown-machine"
            };
            foreach (var (exerciseId, equipmentToken) in specificMachineEquipment)
                Assert.Equal(new[] { equipmentToken }, candidates.Single(candidate => candidate.ExerciseId == exerciseId).RequiredEquipment);

            var hasRequiredEquipment = typeof(TrainingProgramGenerator).GetMethod(
                "HasRequiredEquipment", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            Assert.NotNull(hasRequiredEquipment);
            bool EquipmentMatches(string[] required, string[] available) =>
                (bool)hasRequiredEquipment!.Invoke(null, new object?[]
                {
                    required, available.ToHashSet(StringComparer.OrdinalIgnoreCase)
                })!;
            Assert.False(EquipmentMatches(["machine"], ["chest-press-machine"]));
            Assert.False(EquipmentMatches(["machine"], []));
            Assert.False(EquipmentMatches(["chest-press-machine"], ["machine"]));
            Assert.True(EquipmentMatches(["chest-press-machine"], ["chest-press-machine"]));

            var bandCurl = candidates.Single(candidate => candidate.ExerciseId == "banded-standing-curl");
            Assert.Contains("resistance-band", bandCurl.RequiredEquipment);
            Assert.Equal(TrainingMovementPattern.Squat, candidates.Single(candidate => candidate.ExerciseId == "bodyweight-squat").MovementPattern);
            Assert.Empty(candidates.Single(candidate => candidate.ExerciseId == "bodyweight-squat").RequiredEquipment);
            Assert.Equal(TrainingMovementPattern.SingleLeg, candidates.Single(candidate => candidate.ExerciseId == "bodyweight-reverse-lunge").MovementPattern);
            Assert.Empty(candidates.Single(candidate => candidate.ExerciseId == "bodyweight-reverse-lunge").RequiredEquipment);
            Assert.Equal(TrainingMovementPattern.VerticalPush, candidates.Single(candidate => candidate.ExerciseId == "banded-overhead-press").MovementPattern);
            var bandedStandingRow = candidates.Single(candidate => candidate.ExerciseId == "banded-standing-row");
            Assert.Equal(TrainingMovementPattern.HorizontalPull, bandedStandingRow.MovementPattern);
            Assert.Contains("resistance-band", bandedStandingRow.RequiredEquipment);
            Assert.Contains(TrainingGoal.Strength, bandedStandingRow.SuitableGoals);
            var bandedPushUp = candidates.Single(candidate => candidate.ExerciseId == "banded-push-up");
            Assert.Equal(TrainingMovementPattern.HorizontalPush, bandedPushUp.MovementPattern);
            Assert.Contains("resistance-band", bandedPushUp.RequiredEquipment);
            Assert.Equal(TrainingExperience.Intermediate, bandedPushUp.MinimumExperience);
            Assert.Equal(TrainingMovementPattern.Hinge, candidates.Single(candidate => candidate.ExerciseId == "band-pull-through").MovementPattern);
            var bandAssistedPullUps = candidates.Single(candidate => candidate.ExerciseId == "band-assisted-pull-ups");
            Assert.Equal(new[] { "pull-up-bar", "resistance-band" }, bandAssistedPullUps.RequiredEquipment);

            var bandOnly = TrainingProgramGenerator.Generate(new TrainingProgramGenerationRequest(
                TrainingGoal.Hypertrophy, TrainingExperience.Beginner, new DateOnly(2026, 11, 16), 4,
                [DayOfWeek.Monday, DayOfWeek.Thursday], 90,
                ["resistance-band", "bodyweight"], [], null, false, TrainingProgramSplit.FullBody), candidates);
            Assert.True(bandOnly.Succeeded, string.Join(" | ", bandOnly.Errors));
            var bandOnlyIds = bandOnly.Prescription!.Sessions.SelectMany(session => session.Exercises)
                .Select(exercise => exercise.ExerciseId).ToArray();
            Assert.Contains("bodyweight-squat", bandOnlyIds);
            Assert.Contains("banded-overhead-press", bandOnlyIds);
            Assert.Contains("banded-standing-row", bandOnlyIds);
            Assert.DoesNotContain("band-assisted-pull-ups", bandOnlyIds);
            Assert.Contains(bandOnly.Prescription.QualityReport!.Warnings,
                warning => warning.Contains("tracción vertical", StringComparison.OrdinalIgnoreCase));

            var bandOnlyIntermediate = TrainingProgramGenerator.Generate(new TrainingProgramGenerationRequest(
                TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, new DateOnly(2026, 11, 16), 4,
                [DayOfWeek.Monday, DayOfWeek.Thursday], 90,
                ["resistance-band", "bodyweight"], [], null, false, TrainingProgramSplit.FullBody), candidates);
            Assert.True(bandOnlyIntermediate.Succeeded, string.Join(" | ", bandOnlyIntermediate.Errors));
            Assert.Contains("banded-push-up", bandOnlyIntermediate.Prescription!.Sessions
                .SelectMany(session => session.Exercises).Select(exercise => exercise.ExerciseId));

            var bandOnlyStrength = TrainingProgramGenerator.Generate(new TrainingProgramGenerationRequest(
                TrainingGoal.Strength, TrainingExperience.Beginner, new DateOnly(2026, 11, 16), 4,
                [DayOfWeek.Monday, DayOfWeek.Thursday], 90,
                ["resistance-band", "bodyweight"], [], null, false, TrainingProgramSplit.FullBody), candidates);
            Assert.True(bandOnlyStrength.Succeeded, string.Join(" | ", bandOnlyStrength.Errors));
            Assert.Contains("banded-standing-row", bandOnlyStrength.Prescription!.Sessions
                .SelectMany(session => session.Exercises).Select(exercise => exercise.ExerciseId));

            var bandOnlyUpperLower = TrainingProgramGenerator.Generate(new TrainingProgramGenerationRequest(
                TrainingGoal.Hypertrophy, TrainingExperience.Beginner, new DateOnly(2026, 11, 16), 4,
                [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Thursday, DayOfWeek.Saturday], 90,
                ["resistance-band", "bodyweight"], [], null, false, TrainingProgramSplit.UpperLower), candidates);
            Assert.True(bandOnlyUpperLower.Succeeded, string.Join(" | ", bandOnlyUpperLower.Errors));
            Assert.Contains("bodyweight-reverse-lunge", bandOnlyUpperLower.Prescription!.Sessions
                .SelectMany(session => session.Exercises).Select(exercise => exercise.ExerciseId));

            // Knee-flexion hamstring curls must be available as isolation accessories, not
            // misclassified as hip hinges where they lose to deadlift/RDL pattern selection.
            foreach (var exerciseId in new[] { "leg-curl", "seated-leg-curl", "nordic-hamstring-curl", "ball-leg-curl", "banded-standing-curl", "trx-hamstring-curl" })
            {
                var candidate = candidates.Single(item => item.ExerciseId == exerciseId);
                Assert.Equal(TrainingMovementPattern.Accessory, candidate.MovementPattern);
            }
            var reverseNordic = candidates.Single(candidate => candidate.ExerciseId == "reverse-nordic-curl");
            Assert.Equal(TrainingMovementPattern.Accessory, reverseNordic.MovementPattern);
            Assert.Contains(TrainingMuscleGroup.Quadriceps, reverseNordic.PrimaryMuscleGroups);
            Assert.Empty(reverseNordic.RequiredEquipment);
            await using (var reviewAudit = new NpgsqlCommand("""
                SELECT exercise_id, review_status,
                       COALESCE(review_notes, ''),
                       COALESCE(metadata_enrichment_notes, ''),
                       COALESCE(name_es, ''),
                       COALESCE(difficulty, ''),
                       COALESCE(equipment, '')
                FROM exercise_catalog
                WHERE source = 'repdb-free' AND review_status <> 'approved'
                ORDER BY exercise_id
                """, connection))
            await using (var reader = await reviewAudit.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                {
                    catalogReviewExceptions.Add(new RealCatalogReviewException(
                        reader.GetString(0), reader.GetString(1), reader.GetString(2),
                        reader.GetString(3), reader.GetString(4), reader.GetString(5), reader.GetString(6)));
                }
            }
            await using (var imageAudit = new NpgsqlCommand("""
                SELECT exercise_id, COALESCE(images, '{}'::jsonb)::text
                FROM exercise_catalog
                WHERE source = 'repdb-free'
                ORDER BY exercise_id
                """, connection))
            await using (var reader = await imageAudit.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                {
                    var exerciseId = reader.GetString(0);
                    using var images = JsonDocument.Parse(reader.GetString(1));
                    var root = images.RootElement;
                    var flat = root.ValueKind == JsonValueKind.Object &&
                               root.TryGetProperty("flat", out var flatImages)
                        ? flatImages
                        : root;
                    var hasStart = HasImage(flat, "start");
                    var hasPeak = HasImage(flat, "peak");
                    var hasMain = HasImage(flat, "main");
                    if (!hasStart && !hasPeak && !hasMain)
                        catalogImageMissingIds.Add(exerciseId);
                    else if (!hasStart || !hasPeak)
                        catalogSingleImageOnlyIds.Add(exerciseId);
                }
            }
            generalFitnessCandidateCount = candidates.Count(candidate =>
                candidate.SuitableGoals.Contains(TrainingGoal.GeneralFitness));
            Assert.True(generalFitnessCandidateCount >= 50,
                $"Only {generalFitnessCandidateCount} approved curated RepDB candidates are suitable for general fitness.");
            Assert.True(candidateCount >= 50,
                $"The curated RepDB catalog returned only {candidateCount} approved generator candidates.");
            Assert.True(candidates.Single(candidate => candidate.ExerciseId == "banded-standing-curl").IsUnilateral);
            Assert.True(candidates.Single(candidate => candidate.ExerciseId == "single-arm-db-row").IsUnilateral);
            Assert.False(candidates.Single(candidate => candidate.ExerciseId == "banded-standing-row").IsUnilateral);
            var directCoreExerciseIds = candidates
                .Where(candidate => candidate.PrimaryMuscleGroups.Contains(TrainingMuscleGroup.Abdominals))
                .Select(candidate => candidate.ExerciseId)
                .ToHashSet(StringComparer.Ordinal);

            // Derive the expected cardinality from the same explicit matrix dimensions used
            // to generate scenarios. Adding a split or equipment profile must not leave a stale
            // hard-coded scenario count behind.
            scenarioProfiles = ScenarioProfiles(candidates);
            supportedSplitDaySets = SupportedSplitDaySets();
            expectedScenarioCount = scenarioProfiles.Count
                * Enum.GetValues<TrainingGoal>().Length
                * Enum.GetValues<TrainingExperience>().Length
                * supportedSplitDaySets.Count
                * durationBudgets.Length;

            foreach (var profile in scenarioProfiles)
            foreach (var goal in Enum.GetValues<TrainingGoal>())
            foreach (var experience in Enum.GetValues<TrainingExperience>())
            foreach (var (days, split) in supportedSplitDaySets)
            foreach (var durationMinutes in durationBudgets)
            {
                var request = new TrainingProgramGenerationRequest(
                    goal,
                    experience,
                    new DateOnly(2026, 10, 26),
                    4,
                    days,
                    durationMinutes,
                    profile.AvailableEquipment,
                    profile.ExcludedExerciseIds,
                    null,
                    false,
                    split);
                var generated = TrainingProgramGenerator.Generate(request, candidates);
                var sessions = generated.Prescription?.Sessions ?? [];
                if (generated.Succeeded)
                {
                    foreach (var weekSessions in sessions.GroupBy(session => session.WeekNumber))
                    {
                        var effectiveVolume = TrainingProgramVolumeAllocator.CalculateEffectiveVolume(weekSessions);
                        foreach (var (muscle, sets) in effectiveVolume)
                        {
                            Assert.True(sets <= TrainingProgramVolumeAllocator.AbsoluteWeeklySetCeiling,
                                $"{profile.Name}/{split}/{goal}/{experience}/{days.Count}d/{durationMinutes}m " +
                                $"week {weekSessions.Key}: {muscle} reached {sets} effective sets, above the " +
                                $"{TrainingProgramVolumeAllocator.AbsoluteWeeklySetCeiling} default review ceiling.");
                        }
                    }

                    if (goal == TrainingGoal.Strength)
                        Assert.All(sessions.SelectMany(session => session.Exercises),
                            exercise => Assert.InRange(exercise.Sets, 1, 3));
                }
                Assert.DoesNotContain(sessions.SelectMany(session => session.Exercises),
                    exercise => directCoreExerciseIds.Contains(exercise.ExerciseId));
                var maximumEstimatedMinutes = sessions.Count == 0
                    ? (int?)null
                    : sessions.Max(session => session.EstimatedDurationMinutes);
                var warnings = generated.Prescription?.QualityReport?.Warnings ?? [];
                var selectedExerciseIds = sessions.SelectMany(session => session.Exercises)
                    .Select(exercise => exercise.ExerciseId)
                    .Distinct(StringComparer.Ordinal)
                    .OrderBy(id => id, StringComparer.Ordinal)
                    .ToArray();

                var primaryMuscleSetsPerWeek = sessions
                    .SelectMany(session => session.Exercises.SelectMany(exercise => exercise.PrimaryMuscleGroups
                        .Select(muscle => new { Muscle = muscle.ToString(), session.WeekNumber, exercise.Sets })))
                    .GroupBy(item => item.Muscle)
                    .ToDictionary(
                        group => group.Key,
                        group => (IReadOnlyDictionary<int, int>)group.GroupBy(item => item.WeekNumber)
                            .ToDictionary(week => week.Key, week => week.Sum(item => item.Sets)));
                var secondaryMuscleSetExposurePerWeek = sessions
                    .SelectMany(session => session.Exercises.SelectMany(exercise => exercise.SecondaryMuscleGroups
                        .Select(muscle => new { Muscle = muscle.ToString(), session.WeekNumber, exercise.Sets })))
                    .GroupBy(item => item.Muscle)
                    .ToDictionary(
                        group => group.Key,
                        group => (IReadOnlyDictionary<int, int>)group.GroupBy(item => item.WeekNumber)
                            .ToDictionary(week => week.Key, week => week.Sum(item => item.Sets)));
                var sessionDetails = sessions.Select(session => new RealCatalogSessionResult(
                    session.WeekNumber,
                    session.Day.ToString(),
                    session.Title,
                    session.EstimatedDurationMinutes,
                    session.Exercises.Select(exercise => new RealCatalogExerciseResult(
                        exercise.ExerciseId,
                        exercise.CatalogVersion,
                        exercise.ExerciseNameSnapshot,
                        exercise.Order,
                        exercise.Sets,
                        exercise.MinRepetitions,
                        exercise.MaxRepetitions,
                        exercise.TargetRepetitionsInReserve,
                        exercise.RestSeconds,
                        exercise.ProgressionRule.ToString(),
                        exercise.SelectionRationale,
                        exercise.PrimaryMuscleGroups.Select(muscle => muscle.ToString()).ToArray(),
                        exercise.SecondaryMuscleGroups.Select(muscle => muscle.ToString()).ToArray(),
                        exercise.SmallestLoadIncrementKg,
                        exercise.MaximumLoadIncreasePercent,
                        exercise.WarmupSets,
                        exercise.WarmupNote,
                        exercise.TargetLoadKg,
                        exercise.LoadBasis)).ToArray()))
                    .ToArray();

                scenarioResults.Add(new RealCatalogScenarioResult(
                    $"profile-{profile.Name.ToLowerInvariant()}{(split == TrainingProgramSplit.Automatic ? string.Empty : $"-split-{split.ToString().ToLowerInvariant()}")}-goal-{goal.ToString().ToLowerInvariant()}-experience-{experience.ToString().ToLowerInvariant()}-days-{days.Count}-minutes-{durationMinutes}",
                    profile.Name,
                    profile.AvailableEquipment,
                    profile.ExcludedExerciseIds,
                    goal.ToString(),
                    experience.ToString(),
                    split.ToString(),
                    days.Count,
                    durationMinutes,
                    generated.Succeeded,
                    generated.Errors.ToArray(),
                    maximumEstimatedMinutes,
                    warnings.ToArray(),
                    selectedExerciseIds,
                    primaryMuscleSetsPerWeek,
                    secondaryMuscleSetExposurePerWeek,
                    sessionDetails));
            }

            foreach (var priorityCase in PriorityScenarioCases())
                priorityScenarioResults.Add(GeneratePriorityScenario(priorityCase, scenarioProfiles, candidates));
        }
        finally
        {
            await using var cleanup = new NpgsqlConnection(baseConnectionString);
            await cleanup.OpenAsync();
            await using var dropSchema = new NpgsqlCommand($"DROP SCHEMA IF EXISTS {schema} CASCADE;", cleanup);
            await dropSchema.ExecuteNonQueryAsync();
        }

        var report = new RealCatalogEvaluationReport(
            "training-generator-real-catalog-evaluation-v12",
            DateTimeOffset.UtcNow,
            ExerciseCatalogService.SourceUrl,
            reviewStats?.repDbTotal ?? 0,
            reviewStats?.repDbApproved ?? 0,
            reviewStats?.repDbPending ?? 0,
            reviewStats?.repDbRejected ?? 0,
            catalogReviewExceptions,
            catalogImageMissingIds,
            catalogSingleImageOnlyIds,
            candidates.Select(candidate => candidate.ExerciseId).OrderBy(id => id, StringComparer.Ordinal).ToArray(),
            candidates.OrderBy(candidate => candidate.ExerciseId, StringComparer.Ordinal)
                .Select(candidate => new RealCatalogCandidateDiagnostic(
                    candidate.ExerciseId, candidate.MovementPattern.ToString(),
                    candidate.PrimaryMuscleGroups.Select(muscle => muscle.ToString()).ToArray(),
                    candidate.SecondaryMuscleGroups.Select(muscle => muscle.ToString()).ToArray(),
                    candidate.SuitableGoals.Select(goal => goal.ToString()).ToArray(),
                    candidate.MinimumExperience.ToString(), candidate.RequiredEquipment,
                    candidate.SelectionPriority, candidate.IsUnilateral))
                .ToArray(),
            candidateCount,
            generalFitnessCandidateCount,
            scenarioResults.Count,
            scenarioResults.Count(result => result.Succeeded),
            scenarioResults.Sum(result => result.Errors.Count),
            scenarioResults.Sum(result => result.Warnings.Count),
            scenarioResults,
            priorityScenarioResults);

        var configuredPath = Environment.GetEnvironmentVariable("TRAINING_GENERATOR_REAL_CATALOG_REPORT_PATH");
        if (!string.IsNullOrWhiteSpace(configuredPath))
        {
            var fullPath = Path.GetFullPath(configuredPath);
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
            File.WriteAllText(fullPath, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
        }

        _output.WriteLine(JsonSerializer.Serialize(new
        {
            report.CatalogTotal,
            report.CatalogApproved,
            report.CatalogPending,
            report.CatalogRejected,
            report.CatalogReviewExceptions,
            report.CatalogImageMissingIds,
            report.CatalogSingleImageOnlyIds,
            report.GeneratorCandidateCount,
            report.GeneralFitnessCandidateCount,
            report.ScenarioCount,
            report.SuccessfulScenarios,
            report.GenerationErrorCount,
            report.QualityWarningCount,
            PriorityScenarioCount = report.PriorityScenarios.Count,
            MaximumEstimatedMinutes = scenarioResults.Where(result => result.MaximumEstimatedMinutes.HasValue)
                .Select(result => result.MaximumEstimatedMinutes!.Value)
                .DefaultIfEmpty(0)
                .Max()
        }));

        Assert.Equal("training-generator-real-catalog-evaluation-v12", report.SchemaVersion);
        Assert.Equal(expectedScenarioCount, report.ScenarioCount);
        Assert.Equal(supportedSplitDaySets.Count,
            scenarioResults.Select(result => (result.Split, result.TrainingDaysPerWeek)).Distinct().Count());
        Assert.Equal(scenarioProfiles.Count,
            scenarioResults.Select(result => result.EquipmentProfile).Distinct().Count());
        Assert.Equal(report.ScenarioCount,
            scenarioResults.Select(result => result.ScenarioId).Distinct().Count());
        Assert.Contains(scenarioResults, result => result.Split == TrainingProgramSplit.PushPullLegs.ToString() && result.TrainingDaysPerWeek == 5);
        Assert.Contains(scenarioResults, result => result.Split == TrainingProgramSplit.PushPullLegs.ToString() && result.TrainingDaysPerWeek == 6);
        Assert.All(scenarioResults, result =>
        {
            Assert.Equal(result.TrainingDaysPerWeek * 4, result.Sessions.Count);
            Assert.All(result.Sessions.GroupBy(session => session.WeekNumber), week =>
                Assert.Equal(result.TrainingDaysPerWeek, week.Count()));
        });
        Assert.Equal(report.ScenarioCount, report.SuccessfulScenarios);
        Assert.Equal(0, report.GenerationErrorCount);
        Assert.Equal(PriorityScenarioCases().Count, report.PriorityScenarios.Count);
        Assert.All(report.Scenarios.SelectMany(result => result.Sessions).SelectMany(session => session.Exercises), exercise =>
        {
            Assert.True(exercise.RestSeconds > 0, $"{exercise.ExerciseId} must expose its prescribed rest for duration review.");
            Assert.InRange(exercise.TargetRepetitionsInReserve ?? -1m, 0m, 5m);
            Assert.False(string.IsNullOrWhiteSpace(exercise.ProgressionRule));
            Assert.False(string.IsNullOrWhiteSpace(exercise.SelectionRationale));
            Assert.Null(exercise.TargetLoadKg); // This matrix has no historical load references.
        });
        Assert.All(report.PriorityScenarios, result =>
        {
            Assert.True(result.Succeeded, $"{result.ScenarioId}: {string.Join(" | ", result.Errors)}");
            Assert.Contains(result.ExpectedExerciseId, result.SelectedExerciseIds);
            Assert.NotNull(result.MaximumEstimatedMinutes);
            Assert.True(result.MaximumEstimatedMinutes <= result.RequestedDurationMinutes,
                $"{result.ScenarioId} exceeded its {result.RequestedDurationMinutes}-minute budget.");
            Assert.Contains(result.EffectiveSetsPerWeek.Values, sets => sets > 0m);
        });

        var expectedMinimumByScenario = PriorityScenarioCases()
            .ToDictionary(scenario => scenario.ScenarioId, scenario => scenario.ExpectedMinimumEffectiveSets, StringComparer.Ordinal);
        foreach (var result in report.PriorityScenarios)
        {
            Assert.Equal(expectedMinimumByScenario[result.ScenarioId], result.MinimumExpectedEffectiveSets);
            foreach (var (week, effectiveSets) in result.EffectiveSetsPerWeek)
            {
                var deficitWarning = result.Warnings.FirstOrDefault(warning =>
                    warning.StartsWith($"Semana {week}: {result.PrioritizedMuscle} alcanza ", StringComparison.Ordinal));
                if (effectiveSets < result.MinimumExpectedEffectiveSets)
                {
                    Assert.NotNull(deficitWarning);
                    Assert.True(deficitWarning!.Contains(
                        $"{effectiveSets.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)} series",
                        StringComparison.Ordinal),
                        $"{result.ScenarioId}, week {week}: warning must report the final {effectiveSets:0.##} effective sets.");
                    if (week <= 2)
                        Assert.True(deficitWarning.Contains("rampa introductoria", StringComparison.OrdinalIgnoreCase),
                            $"{result.ScenarioId}, week {week}: introductory ramp must be identified in the warning.");
                }
                else
                {
                    Assert.Null(deficitWarning);
                }
            }
        }
        Assert.Equal(report.CatalogTotal, report.CatalogApproved);
        Assert.Equal(0, report.CatalogPending);
        Assert.Equal(0, report.CatalogRejected);
        Assert.Equal(report.CatalogTotal, report.GeneratorCandidateCount);
        Assert.Equal(104, report.GeneratorCandidateCount);
        Assert.Empty(report.CatalogImageMissingIds);
        var beginnerHomeScenario = scenarioResults.Single(result =>
            result.ScenarioId == "profile-homegymwithbandsandball-goal-hypertrophy-experience-beginner-days-2-minutes-90");
        // The beginner home plan already reaches the reduced secondary hamstring target
        // through its loaded hip hinge; a direct band curl must not displace quads/calves.
        Assert.Contains("dumbbell-romanian-deadlift", beginnerHomeScenario.SelectedExerciseIds);
        var intermediateHomeScenario = scenarioResults.Single(result =>
            result.ScenarioId == "profile-homegymwithbandsandball-goal-hypertrophy-experience-intermediate-days-2-minutes-90");
        // Intermediate home plans retain a loaded hinge; direct knee-flexion accessories
        // remain optional when the higher-priority muscle groups still need slots.
        Assert.Contains("deadlift", intermediateHomeScenario.SelectedExerciseIds);
        var noMachineQuadScenario = scenarioResults.Single(result =>
            result.ScenarioId == "profile-nocableormachines-goal-hypertrophy-experience-intermediate-days-2-minutes-90");
        Assert.Contains("reverse-nordic-curl", noMachineQuadScenario.SelectedExerciseIds);
        var dumbbellOnlyChestScenario = scenarioResults.Single(result =>
            result.ScenarioId == "profile-dumbbellsbenchpullup-goal-hypertrophy-experience-intermediate-days-2-minutes-90");
        Assert.Contains("db-fly", dumbbellOnlyChestScenario.SelectedExerciseIds);
        Assert.Contains(TrainingMuscleGroup.Chest, candidates.Single(candidate => candidate.ExerciseId == "db-fly").PrimaryMuscleGroups);
        Assert.DoesNotContain("db-fly", catalogSingleImageOnlyIds);

        Assert.All(scenarioResults, result =>
        {
            Assert.NotNull(result.MaximumEstimatedMinutes);
            Assert.True(result.MaximumEstimatedMinutes <= result.RequestedDurationMinutes,
                $"{result.ScenarioId} estimated {result.MaximumEstimatedMinutes} minutes for a {result.RequestedDurationMinutes}-minute limit.");
        });

        // FullBody means the main loaded movement patterns are trained in each workout,
        // not split into mutually exclusive A/B muscle groups.
        var patternByExerciseId = candidates.ToDictionary(
            candidate => candidate.ExerciseId, candidate => candidate.MovementPattern, StringComparer.Ordinal);
        var requiredFullBodyPatterns = new[]
        {
            TrainingMovementPattern.Squat,
            TrainingMovementPattern.Hinge,
            TrainingMovementPattern.HorizontalPush,
            TrainingMovementPattern.HorizontalPull,
            TrainingMovementPattern.VerticalPush,
            TrainingMovementPattern.VerticalPull
        };
        var fullBodyTwoDayScenarios = scenarioResults.Where(result =>
            result.Split == TrainingProgramSplit.FullBody.ToString() && result.TrainingDaysPerWeek == 2).ToArray();
        Assert.NotEmpty(fullBodyTwoDayScenarios);
        foreach (var scenario in fullBodyTwoDayScenarios)
        {
            var hasCompatibleVerticalPull = HasCompatibleVerticalPull(candidates, scenario);
            var patternsRequiredForScenario = scenario.Goal == TrainingGoal.Strength.ToString() && scenario.RequestedDurationMinutes == 35
                ? requiredFullBodyPatterns.Where(pattern => pattern != TrainingMovementPattern.VerticalPush).ToArray()
                : requiredFullBodyPatterns;
            foreach (var session in scenario.Sessions)
            {
                var selectedPatterns = session.Exercises
                    .Select(exercise => patternByExerciseId[exercise.ExerciseId])
                    .ToHashSet();
                foreach (var pattern in patternsRequiredForScenario)
                {
                    if (pattern == TrainingMovementPattern.VerticalPull && !hasCompatibleVerticalPull)
                    {
                        // Do not invent equipment or violate the user's experience level.
                        // The generator retains a horizontal row when no vertical-pull option exists.
                        Assert.Contains(TrainingMovementPattern.HorizontalPull, selectedPatterns);
                        continue;
                    }
                    Assert.Contains(pattern, selectedPatterns);
                }
            }
        }
    }


    private static IReadOnlyList<RealCatalogPriorityScenarioCase> PriorityScenarioCases() =>
    [
        new("priority-calves-fullgym-90", "FullGym", TrainingGoal.Hypertrophy, TrainingExperience.Advanced,
            TrainingProgramSplit.FullBody, [DayOfWeek.Monday, DayOfWeek.Thursday], 90,
            TrainingMuscleGroup.Calves, 3, 18, "machine-calf-raise"),
        new("priority-calves-bandsonly-90", "BandsOnly", TrainingGoal.Hypertrophy, TrainingExperience.Beginner,
            TrainingProgramSplit.FullBody, [DayOfWeek.Monday, DayOfWeek.Thursday], 90,
            TrainingMuscleGroup.Calves, 3, 14, "bodyweight-calf-raise"),
        new("priority-calves-nocables-60", "NoCableOrMachines", TrainingGoal.Hypertrophy, TrainingExperience.Intermediate,
            TrainingProgramSplit.FullBody, [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday], 60,
            TrainingMuscleGroup.Calves, 3, 17, "bodyweight-calf-raise")
    ];

    private static RealCatalogPriorityScenarioResult GeneratePriorityScenario(
        RealCatalogPriorityScenarioCase scenario,
        IReadOnlyList<RealCatalogScenarioProfile> profiles,
        IReadOnlyList<TrainingExerciseCandidate> candidates)
    {
        var profile = profiles.Single(item => item.Name == scenario.EquipmentProfile);
        var request = new TrainingProgramGenerationRequest(
            scenario.Goal,
            scenario.Experience,
            new DateOnly(2026, 11, 16),
            4,
            scenario.Days,
            scenario.DurationMinutes,
            profile.AvailableEquipment,
            profile.ExcludedExerciseIds,
            [new TrainingMuscleVolumeTarget(scenario.Muscle, Priority: scenario.Priority)],
            false,
            scenario.Split);
        var generated = TrainingProgramGenerator.Generate(request, candidates);
        var sessions = generated.Prescription?.Sessions ?? [];
        var effectiveSetsPerWeek = sessions.GroupBy(session => session.WeekNumber)
            .ToDictionary(week => week.Key, week =>
            {
                var volume = TrainingProgramVolumeAllocator.CalculateEffectiveVolume(week);
                return volume.TryGetValue(scenario.Muscle, out var sets) ? sets : 0m;
            });
        var selectedExerciseIds = sessions.SelectMany(session => session.Exercises)
            .Select(exercise => exercise.ExerciseId)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray();
        var sessionDetails = sessions.Select(session => new RealCatalogSessionResult(
            session.WeekNumber,
            session.Day.ToString(),
            session.Title,
            session.EstimatedDurationMinutes,
            session.Exercises.Select(exercise => new RealCatalogExerciseResult(
                exercise.ExerciseId,
                exercise.CatalogVersion,
                exercise.ExerciseNameSnapshot,
                exercise.Order,
                exercise.Sets,
                exercise.MinRepetitions,
                exercise.MaxRepetitions,
                exercise.TargetRepetitionsInReserve,
                exercise.RestSeconds,
                exercise.ProgressionRule.ToString(),
                exercise.SelectionRationale,
                exercise.PrimaryMuscleGroups.Select(muscle => muscle.ToString()).ToArray(),
                exercise.SecondaryMuscleGroups.Select(muscle => muscle.ToString()).ToArray(),
                exercise.SmallestLoadIncrementKg,
                exercise.MaximumLoadIncreasePercent,
                exercise.WarmupSets,
                exercise.WarmupNote,
                exercise.TargetLoadKg,
                exercise.LoadBasis)).ToArray()))
            .ToArray();

        return new RealCatalogPriorityScenarioResult(
            scenario.ScenarioId,
            scenario.EquipmentProfile,
            profile.AvailableEquipment,
            scenario.Goal.ToString(),
            scenario.Experience.ToString(),
            scenario.Split.ToString(),
            scenario.Days.Count,
            scenario.DurationMinutes,
            scenario.Muscle.ToString(),
            scenario.Priority,
            scenario.ExpectedMinimumEffectiveSets,
            scenario.ExpectedExerciseId,
            generated.Succeeded,
            generated.Errors.ToArray(),
            sessions.Count == 0 ? null : sessions.Max(session => session.EstimatedDurationMinutes),
            generated.Prescription?.QualityReport?.Warnings ?? [],
            selectedExerciseIds,
            effectiveSetsPerWeek,
            sessionDetails);
    }

    private static bool HasCompatibleVerticalPull(
        IReadOnlyCollection<TrainingExerciseCandidate> candidates,
        RealCatalogScenarioResult scenario)
    {
        var availableEquipment = scenario.AvailableEquipment
            .Select(NormalizeEquipmentToken)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var excluded = scenario.ExcludedExerciseIds.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var goal = Enum.Parse<TrainingGoal>(scenario.Goal);
        var experience = Enum.Parse<TrainingExperience>(scenario.Experience);

        return candidates.Any(candidate =>
            candidate.MovementPattern == TrainingMovementPattern.VerticalPull &&
            (candidate.IsReviewed || candidate.IsOwnedByCurrentProfessional) &&
            candidate.SuitableGoals.Contains(goal) &&
            (int)candidate.MinimumExperience <= (int)experience &&
            !excluded.Contains(candidate.ExerciseId) &&
            candidate.RequiredEquipment.All(required => IsEquipmentAvailable(required, availableEquipment)));
    }

    private static string NormalizeEquipmentToken(string value) =>
        string.Join("-", value.Trim().ToLowerInvariant()
            .Replace('_', ' ')
            .Split(' ', StringSplitOptions.RemoveEmptyEntries));

    private static bool IsEquipmentAvailable(string required, IReadOnlySet<string> available)
    {
        var token = NormalizeEquipmentToken(required);
        return available.Contains(token);
    }

    private static IReadOnlyList<RealCatalogScenarioProfile> ScenarioProfiles(
        IReadOnlyList<TrainingExerciseCandidate> candidates)
    {
        var excludedFallbacks = candidates
            .Where(candidate => candidate.MovementPattern != TrainingMovementPattern.Accessory)
            .GroupBy(candidate => candidate.MovementPattern)
            .Where(group => group.Count() > 1)
            .Select(group => group
                .OrderByDescending(candidate => candidate.SelectionPriority)
                .ThenBy(candidate => candidate.ExerciseId, StringComparer.Ordinal)
                .First().ExerciseId)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray();

        return
        [
            new("FullGym", ["barbell", "dumbbell", "bench", "pull_up_bar", "cable", "kettlebell", "ez_bar", "trap-bar", "smith-machine", "ab_wheel", "assisted-pull-up-machine", "chest-press-machine", "chest-supported-row-machine", "hip-abduction-machine", "hip-adduction-machine", "back-extension-machine", "bicep-curl-machine", "calf-raise-machine", "chest-fly-machine", "reverse-fly-machine", "ab-crunch-machine", "shoulder-press-machine", "pec-deck-machine", "glute-drive-machine", "seated-calf-raise-machine", "plate-loaded-lateral-raise-machine", "standing-calf-raise-machine", "lat-pulldown-machine", "leg-press-machine", "hack-squat-machine", "leg-curl-machine", "leg-extension-machine"], []),
            new("NoCableOrMachines", ["barbell", "dumbbell", "bench", "pull_up_bar", "kettlebell", "ez_bar", "bodyweight"], []),
            new("HomeGymWithBandsAndBall", ["barbell", "dumbbell", "bench", "pull_up_bar", "kettlebell", "ez_bar", "bodyweight", "resistance-band", "stability-ball", "suspension-trainer"], []),
            new("BandsOnly", ["resistance-band", "bodyweight"], []),
            new("DumbbellsBenchPullup", ["dumbbell", "bench", "pull_up_bar", "bodyweight"], []),
            new("RestrictedWithExclusions", ["barbell", "dumbbell", "bench", "pull_up_bar", "kettlebell", "bodyweight"], excludedFallbacks)
        ];
    }

    private sealed record RealCatalogPriorityScenarioCase(
        string ScenarioId,
        string EquipmentProfile,
        TrainingGoal Goal,
        TrainingExperience Experience,
        TrainingProgramSplit Split,
        IReadOnlyList<DayOfWeek> Days,
        int DurationMinutes,
        TrainingMuscleGroup Muscle,
        int Priority,
        int ExpectedMinimumEffectiveSets,
        string ExpectedExerciseId);

    private sealed record RealCatalogScenarioProfile(
        string Name,
        IReadOnlyList<string> AvailableEquipment,
        IReadOnlyList<string> ExcludedExerciseIds);

    private static bool HasImage(JsonElement images, string key) =>
        images.ValueKind == JsonValueKind.Object &&
        images.TryGetProperty(key, out var image) &&
        image.ValueKind == JsonValueKind.String &&
        !string.IsNullOrWhiteSpace(image.GetString());

    // Exercise every supported split/day-count combination with the same six equipment profiles,
    // three goals, three experience levels and three session-duration budgets (1,944 scenarios total).
    private static IReadOnlyList<(IReadOnlyList<DayOfWeek> Days, TrainingProgramSplit Split)> SupportedSplitDaySets() =>
    [
        (new[] { DayOfWeek.Monday, DayOfWeek.Thursday }, TrainingProgramSplit.Automatic),
        (new[] { DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday }, TrainingProgramSplit.Automatic),
        (new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Thursday, DayOfWeek.Saturday }, TrainingProgramSplit.Automatic),
        (new[] { DayOfWeek.Monday, DayOfWeek.Thursday }, TrainingProgramSplit.FullBody),
        (new[] { DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday }, TrainingProgramSplit.FullBody),
        (new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Thursday, DayOfWeek.Saturday }, TrainingProgramSplit.FullBody),
        (new[] { DayOfWeek.Monday, DayOfWeek.Thursday }, TrainingProgramSplit.UpperLower),
        (new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Thursday, DayOfWeek.Saturday }, TrainingProgramSplit.UpperLower),
        (new[] { DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday }, TrainingProgramSplit.PushPullLegs),
        (new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Thursday, DayOfWeek.Friday }, TrainingProgramSplit.PushPullLegs),
        (new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday }, TrainingProgramSplit.PushPullLegs),
        (new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday }, TrainingProgramSplit.PushPullLegs)
    ];

    private sealed class FixedHttpClientFactory(HttpClient client) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => client;
    }

    private sealed record RealCatalogScenarioResult(
        string ScenarioId,
        string EquipmentProfile,
        IReadOnlyList<string> AvailableEquipment,
        IReadOnlyList<string> ExcludedExerciseIds,
        string Goal,
        string Experience,
        string Split,
        int TrainingDaysPerWeek,
        int RequestedDurationMinutes,
        bool Succeeded,
        IReadOnlyList<string> Errors,
        int? MaximumEstimatedMinutes,
        IReadOnlyList<string> Warnings,
        IReadOnlyList<string> SelectedExerciseIds,
        IReadOnlyDictionary<string, IReadOnlyDictionary<int, int>> PrimaryMuscleSetsPerWeek,
        IReadOnlyDictionary<string, IReadOnlyDictionary<int, int>> SecondaryMuscleSetExposurePerWeek,
        IReadOnlyList<RealCatalogSessionResult> Sessions);

    private sealed record RealCatalogSessionResult(
        int WeekNumber,
        string Day,
        string Title,
        int EstimatedDurationMinutes,
        IReadOnlyList<RealCatalogExerciseResult> Exercises);

    private sealed record RealCatalogExerciseResult(
        string ExerciseId,
        string CatalogVersion,
        string ExerciseName,
        int Order,
        int Sets,
        int MinRepetitions,
        int MaxRepetitions,
        decimal? TargetRepetitionsInReserve,
        int RestSeconds,
        string ProgressionRule,
        string SelectionRationale,
        IReadOnlyList<string> PrimaryMuscles,
        IReadOnlyList<string> SecondaryMuscles,
        decimal? SmallestLoadIncrementKg,
        decimal? MaximumLoadIncreasePercent,
        int? WarmupSets,
        string? WarmupNote,
        decimal? TargetLoadKg,
        string? LoadBasis);

    private sealed record RealCatalogCandidateDiagnostic(
        string ExerciseId,
        string MovementPattern,
        IReadOnlyList<string> PrimaryMuscles,
        IReadOnlyList<string> SecondaryMuscles,
        IReadOnlyList<string> SuitableGoals,
        string MinimumExperience,
        IReadOnlyList<string> RequiredEquipment,
        int SelectionPriority,
        bool IsUnilateral);

    private sealed record RealCatalogReviewException(
        string ExerciseId,
        string ReviewStatus,
        string ReviewNotes,
        string MetadataEnrichmentNotes,
        string NameEs,
        string Difficulty,
        string Equipment);

    private sealed record RealCatalogPriorityScenarioResult(
        string ScenarioId,
        string EquipmentProfile,
        IReadOnlyList<string> AvailableEquipment,
        string Goal,
        string Experience,
        string Split,
        int TrainingDaysPerWeek,
        int RequestedDurationMinutes,
        string PrioritizedMuscle,
        int Priority,
        int MinimumExpectedEffectiveSets,
        string ExpectedExerciseId,
        bool Succeeded,
        IReadOnlyList<string> Errors,
        int? MaximumEstimatedMinutes,
        IReadOnlyList<string> Warnings,
        IReadOnlyList<string> SelectedExerciseIds,
        IReadOnlyDictionary<int, decimal> EffectiveSetsPerWeek,
        IReadOnlyList<RealCatalogSessionResult> Sessions);

    private sealed record RealCatalogEvaluationReport(
        string SchemaVersion,
        DateTimeOffset GeneratedAt,
        string SourceUrl,
        long CatalogTotal,
        long CatalogApproved,
        long CatalogPending,
        long CatalogRejected,
        IReadOnlyList<RealCatalogReviewException> CatalogReviewExceptions,
        IReadOnlyList<string> CatalogImageMissingIds,
        IReadOnlyList<string> CatalogSingleImageOnlyIds,
        IReadOnlyList<string> CandidateIds,
        IReadOnlyList<RealCatalogCandidateDiagnostic> CandidateDiagnostics,
        int GeneratorCandidateCount,
        int GeneralFitnessCandidateCount,
        int ScenarioCount,
        int SuccessfulScenarios,
        int GenerationErrorCount,
        int QualityWarningCount,
        IReadOnlyList<RealCatalogScenarioResult> Scenarios,
        IReadOnlyList<RealCatalogPriorityScenarioResult> PriorityScenarios);
}
