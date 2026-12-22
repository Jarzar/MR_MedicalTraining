using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(
    fileName = "TrainingCaseLibrary",
    menuName = "MR Medical Training/Case Library")]
public class TrainingCaseLibrary : ScriptableObject
{
    [SerializeField]
    private List<TrainingCaseDefinition> cases =
        new List<TrainingCaseDefinition>();

    public int Count => cases == null ? 0 : cases.Count;

    public TrainingCaseDefinition GetCase(int index)
    {
        if (cases == null || index < 0 || index >= cases.Count)
            return null;

        return cases[index];
    }

    public TrainingCaseDefinition FindByModelLabel(string label)
    {
        if (string.IsNullOrWhiteSpace(label) || cases == null)
            return null;

        string normalized = label.Trim().ToLowerInvariant();

        foreach (TrainingCaseDefinition item in cases)
        {
            if (item == null)
                continue;
            if (item.modelLabel.Trim().ToLowerInvariant() == normalized)
                return item;
        }
        return null;
    }
}
