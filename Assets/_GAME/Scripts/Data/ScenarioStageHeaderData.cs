using System;

[Serializable]
public sealed class ScenarioStageHeaderData : ScenarioStageData
{
    public override STAGE_TYPE stageType => STAGE_TYPE.HEADER;
}
