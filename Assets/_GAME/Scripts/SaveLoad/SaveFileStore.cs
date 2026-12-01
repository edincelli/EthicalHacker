using System;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

public sealed class UnsupportedSaveVersionException : Exception
{
    public UnsupportedSaveVersionException() : base("This save uses an unsupported format. Install a compatible game version.") { }
}

/// <summary>Owns slot files and preserves a validated previous generation.</summary>
public sealed class SaveFileStore
{
    private readonly string directory;
    public SaveFileStore(string directory) => this.directory = directory;

    public bool Exists(string slot) => File.Exists(PathFor(slot)) || File.Exists(PathFor(slot) + ".bak");

    public SaveInfo Read(string slot, out bool recovered)
    {
        recovered = false;
        try { return ReadFile(PathFor(slot), slot); }
        catch (UnsupportedSaveVersionException) { throw; }
        catch (Exception ex) when (ex is IOException || ex is JsonException || ex is InvalidOperationException)
        {
            if (!File.Exists(PathFor(slot) + ".bak"))
                throw new IOException("This save could not be read and no backup is available.", ex);
            var backup = ReadFile(PathFor(slot) + ".bak", slot);
            recovered = true;
            return backup;
        }
    }

    public void Write(SaveInfo save)
    {
        Validate(save, save.slotId);
        Directory.CreateDirectory(directory);
        string path = PathFor(save.slotId);
        string temporary = path + ".tmp";
        // Do not replace a newer format or turn a damaged primary into the backup.
        bool validPrimary = false;
        if (File.Exists(path))
        {
            try { ReadFile(path, save.slotId); validPrimary = true; }
            catch (UnsupportedSaveVersionException) { throw; }
            catch (Exception ex) when (ex is IOException || ex is JsonException || ex is InvalidOperationException) { }
        }
        byte[] bytes = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(save, ScenarioSnapshot.JsonSettings));
        using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            stream.Write(bytes, 0, bytes.Length);
            stream.Flush(true);
        }
        ReadFile(temporary, save.slotId);
        if (File.Exists(path))
        {
            try { File.Replace(temporary, path, validPrimary ? path + ".bak" : null); }
            catch (PlatformNotSupportedException)
            {
                if (validPrimary) File.Copy(path, path + ".bak", true);
                File.Delete(path);
                File.Move(temporary, path);
            }
        }
        else File.Move(temporary, path);
    }

    public void Delete(string slot)
    {
        string path = PathFor(slot);
        foreach (string suffix in new[] { "", ".bak", ".tmp" })
            if (File.Exists(path + suffix)) File.Delete(path + suffix);
    }

    private string PathFor(string slot)
    {
        if (string.IsNullOrWhiteSpace(slot) || !System.Text.RegularExpressions.Regex.IsMatch(slot, @"^[A-Za-z0-9_-]+$"))
            throw new InvalidOperationException("Invalid save slot ID.");
        return Path.Combine(directory, slot + ".json");
    }

    private static SaveInfo ReadFile(string path, string slot)
    {
        var json = JObject.Parse(File.ReadAllText(path));
        if (json["formatVersion"]?.Type != JTokenType.Integer)
            throw new JsonSerializationException("The save format version is missing or invalid.");
        if (json.Value<long>("formatVersion") != SaveInfo.CurrentFormatVersion)
            throw new UnsupportedSaveVersionException();
        var save = json.ToObject<SaveInfo>(JsonSerializer.Create(ScenarioSnapshot.JsonSettings));
        Validate(save, slot);
        return save;
    }

    private static void Validate(SaveInfo save, string slot)
    {
        if (save == null || save.slotId != slot || save.history == null || save.questionProgress == null ||
            save.decisions == null || save.pointOfInterestDecisions == null || save.unlockedSkills == null || save.moneyHistory == null)
            throw new InvalidOperationException("The save is incomplete.");
        if (save.formatVersion != SaveInfo.CurrentFormatVersion) throw new UnsupportedSaveVersionException();
        ScenarioSnapshot.Validate(save.scenarioSnapshot);
        if (save.unlockedSkills.Exists(id => !save.scenarioSnapshot.skills.Exists(s => s.id == id)))
            throw new InvalidOperationException("The save refers to an unknown skill.");
        foreach (var progress in save.questionProgress)
        {
            var question = save.scenarioSnapshot.stages.Find(s => s.id == progress?.stageId) as ScenarioStageQuestionData;
            if (question == null || progress.incorrectAnswers == null || progress.incorrectAnswers.Exists(i =>
                i < 0 || i >= question.answers.Count || i == question.correctAnswerIndex))
                throw new InvalidOperationException("The saved question progress is invalid.");
        }
        if (save.stageIndex < -1 || save.stageIndex >= save.scenarioSnapshot.stages.Count ||
            (save.stageIndex >= 0 && save.stageId != save.scenarioSnapshot.stages[save.stageIndex].id) ||
            (save.scenarioCompleted && save.stageIndex != save.scenarioSnapshot.stages.Count - 1))
            throw new InvalidOperationException("The saved stage is invalid.");
        long previous = 0;
        foreach (var entry in save.history)
        {
            if (entry == null || entry.sequence <= previous || string.IsNullOrWhiteSpace(entry.targetId) ||
                !Enum.IsDefined(typeof(GameHistoryKind), entry.kind))
                throw new InvalidOperationException("The saved history is invalid.");
            previous = entry.sequence;
            if (entry.kind == GameHistoryKind.PointOfInterestCompleted)
            {
                var poi = save.scenarioSnapshot.pointsOfInterest.Find(p => p.id == entry.targetId);
                if (poi == null || entry.optionIndex < -1 || entry.optionIndex >= poi.decisions.Count ||
                    (entry.optionIndex == -1 && poi.decisions.Count != 0))
                    throw new InvalidOperationException("The saved activity is invalid.");
            }
            else
            {
                var stage = save.scenarioSnapshot.stages.Find(s => s.id == entry.targetId);
                if (stage == null) throw new InvalidOperationException("History refers to an unknown stage.");
                if (entry.kind == GameHistoryKind.CorrectAnswer || entry.kind == GameHistoryKind.IncorrectAnswer)
                {
                    if (!(stage is ScenarioStageQuestionData question) || entry.optionIndex < 0 || entry.optionIndex >= question.answers.Count)
                        throw new InvalidOperationException("The saved answer is invalid.");
                }
                if (entry.kind == GameHistoryKind.DecisionSelected &&
                    (!(stage is ScenarioStageDecisionData decision) || entry.optionIndex < 0 || entry.optionIndex >= decision.options.Count))
                    throw new InvalidOperationException("The saved decision is invalid.");
                if ((entry.kind == GameHistoryKind.SkillUnlocked && !(stage is ScenarioStageUnlockSkillData)) ||
                    (entry.kind == GameHistoryKind.MapCompleted && !(stage is ScenarioStageMapInteractionData)))
                    throw new InvalidOperationException("The saved action has an invalid stage type.");
            }
        }
    }
}
