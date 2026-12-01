using System;
using UnityEngine;

[Serializable]
public sealed class ResourceData
{
    public string id;
    public string title;
    [TextArea(5, 30)] public string text;
}
