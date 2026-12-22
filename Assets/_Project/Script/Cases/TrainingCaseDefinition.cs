using System;
using UnityEngine;

[Serializable]
public class MedicineChoice
{
    public string optionId = "MED_A";

    public string displayName =
        "Medicine name - strength - dosage form";

    [TextArea(2, 4)]
    public string shortReason;

    public bool IsConfigured()
    {
        return !string.IsNullOrWhiteSpace(optionId) &&
               !string.IsNullOrWhiteSpace(displayName);
    }
}

[Serializable]
public class PrescriptionData
{
    [Header("Patient")]
    public string simulatedPatientId = "SIM-001";

    [Header("Prescription Details")]
    public string diagnosis = "Diagnosis";
    public string medicineName = "Medicine name";
    public string strength = "Strength";
    public string dosageForm = "Tablet";

    [Min(1)]
    public int quantity = 1;

    [TextArea(2, 4)]
    public string directions =
        "Dispensing directions";

    public string GetMedicineDescription()
    {
        string description =
            $"{medicineName} {strength}".Trim();

        if (!string.IsNullOrWhiteSpace(dosageForm))
        {
            description += $" ({dosageForm})";
        }

        return description;
    }

    public bool TryValidate(out string validationMessage)
    {
        if (string.IsNullOrWhiteSpace(simulatedPatientId))
        {
            validationMessage =
                "Simulated Patient ID is empty.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(diagnosis))
        {
            validationMessage =
                "Diagnosis is empty.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(medicineName))
        {
            validationMessage =
                "Prescribed Medicine is empty.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(strength))
        {
            validationMessage =
                "Prescription Strength is empty.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(dosageForm))
        {
            validationMessage =
                "Dosage Form is empty.";
            return false;
        }

        if (quantity <= 0)
        {
            validationMessage =
                "Prescription Quantity must be greater than zero.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(directions))
        {
            validationMessage =
                "Prescription Directions are empty.";
            return false;
        }

        validationMessage = string.Empty;
        return true;
    }
}

[CreateAssetMenu(
    fileName = "Case_Prescription_01",
    menuName = "MR Medical Training/Training Case")]
public class TrainingCaseDefinition : ScriptableObject
{
    private const int RequiredMedicineChoiceCount = 3;

    [Header("Identity")]
    public string caseId = "CASE_01";

    public string displayName =
        "Prescription Training Case 01";

    /*
     * Dipertahankan agar TrainingCaseLibrary lama
     * tetap bisa dikompilasi. Controller baru tidak
     * lagi menggunakan Model Label.
     */
    [HideInInspector]
    public string modelLabel = "unused";

    [Header("Preparation")]
    public string caseTitle =
        "Prescription Training Case 01";

    [TextArea(2, 5)]
    public string preparationInstruction =
        "Review the simulated patient information, " +
        "then continue to check the prescription.";

    [Header("Prescription")]
    public PrescriptionData prescription =
        new PrescriptionData();

    [Header("Prescription Check")]
    [TextArea(2, 4)]
    public string prescriptionCheckPrompt =
        "Does this prescription match the patient case?";

    [Tooltip(
        "Aktifkan jika resep sesuai dengan data pasien. " +
        "Nonaktifkan jika resep mengandung kesalahan.")]
    public bool prescriptionIsValid = true;

    [TextArea(2, 4)]
    public string correctPrescriptionFeedback =
        "Correct. The prescription has been checked.";

    [TextArea(2, 4)]
    public string wrongPrescriptionFeedback =
        "Incorrect. Review the patient and prescription data again.";

    [Header("Medicine Options")]
    public MedicineChoice[] medicineChoices =
        new MedicineChoice[RequiredMedicineChoiceCount];

    [Range(0, RequiredMedicineChoiceCount - 1)]
    public int correctChoiceIndex;

    [Header("Medicine Feedback")]
    [TextArea(2, 5)]
    public string correctFeedback;

    [TextArea(2, 5)]
    public string incorrectFeedback;

    [Header("Progressive Hints")]
    [TextArea(2, 5)]
    public string[] progressiveHints;

    [Header("Clinical Review")]
    public string contentVersion = "draft-01";
    public bool clinicallyReviewed;
    public string reviewerCode;

    [TextArea(2, 5)]
    public string sourceReference;

    public bool IsConfigured()
    {
        return TryValidate(out _);
    }

    public bool IsPrescriptionAnswerCorrect(
        bool selectedAsValid)
    {
        return selectedAsValid == prescriptionIsValid;
    }

    public string GetPrescriptionFeedback(
        bool selectedAsValid)
    {
        return IsPrescriptionAnswerCorrect(selectedAsValid)
            ? correctPrescriptionFeedback
            : wrongPrescriptionFeedback;
    }

    public bool TryValidate(
        out string validationMessage)
    {
        if (string.IsNullOrWhiteSpace(caseId))
        {
            validationMessage =
                "Case ID is empty.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(displayName))
        {
            validationMessage =
                $"Display Name in {caseId} is empty.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(caseTitle))
        {
            validationMessage =
                $"Case Title in {caseId} is empty.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(
                preparationInstruction))
        {
            validationMessage =
                $"Preparation Instruction in {caseId} is empty.";
            return false;
        }

        if (prescription == null)
        {
            validationMessage =
                $"Prescription data in {caseId} is missing.";
            return false;
        }

        if (!prescription.TryValidate(
                out string prescriptionError))
        {
            validationMessage =
                $"{caseId}: {prescriptionError}";
            return false;
        }

        if (string.IsNullOrWhiteSpace(
                prescriptionCheckPrompt))
        {
            validationMessage =
                $"Prescription Check Prompt in {caseId} is empty.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(
                correctPrescriptionFeedback))
        {
            validationMessage =
                $"Correct Prescription Feedback in " +
                $"{caseId} is empty.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(
                wrongPrescriptionFeedback))
        {
            validationMessage =
                $"Wrong Prescription Feedback in " +
                $"{caseId} is empty.";
            return false;
        }

        if (medicineChoices == null ||
            medicineChoices.Length !=
            RequiredMedicineChoiceCount)
        {
            validationMessage =
                $"{caseId} must contain exactly " +
                $"{RequiredMedicineChoiceCount} medicine choices.";
            return false;
        }

        for (int index = 0;
             index < medicineChoices.Length;
             index++)
        {
            MedicineChoice choice =
                medicineChoices[index];

            if (choice == null ||
                !choice.IsConfigured())
            {
                validationMessage =
                    $"Medicine choice {index} in " +
                    $"{caseId} is incomplete.";
                return false;
            }

            for (int comparisonIndex = index + 1;
                 comparisonIndex < medicineChoices.Length;
                 comparisonIndex++)
            {
                MedicineChoice comparisonChoice =
                    medicineChoices[comparisonIndex];

                if (comparisonChoice != null &&
                    choice.optionId ==
                    comparisonChoice.optionId)
                {
                    validationMessage =
                        $"Duplicate Option ID " +
                        $"{choice.optionId} in {caseId}.";
                    return false;
                }
            }
        }

        if (correctChoiceIndex < 0 ||
            correctChoiceIndex >= medicineChoices.Length)
        {
            validationMessage =
                $"Correct Choice Index in {caseId} is invalid.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(correctFeedback))
        {
            validationMessage =
                $"Correct Medicine Feedback in " +
                $"{caseId} is empty.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(incorrectFeedback))
        {
            validationMessage =
                $"Incorrect Medicine Feedback in " +
                $"{caseId} is empty.";
            return false;
        }

        validationMessage = string.Empty;
        return true;
    }
}