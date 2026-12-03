using System;
using UnityEngine;
using TMPro;

namespace TWGSRussifier
{
    public class TextLocalizer : MonoBehaviour
    {
        public string key = null!;
        // Optional: values for {0}, {1}... in the localized text (for example the mod version in TWGS_Menu_ModInfo).
        public object[]? formatArgs;
        private TextMeshProUGUI textComponent = null!;
        private bool initialized = false;
        
        private void Awake()
        {
            textComponent = GetComponent<TextMeshProUGUI>();
            ApplyLocalization(); 
            initialized = true;
        }

        private void OnEnable()
        {
            if (initialized)
                ApplyLocalization();
        }

        public object? RefreshLocalization()
        {
            return ApplyLocalization();
        }

        private object? ApplyLocalization()
        {
            if (textComponent != null && !string.IsNullOrEmpty(key) && Singleton<LocalizationManager>.Instance != null)
            {
                if (Singleton<LocalizationManager>.Instance.HasKey(key))
                {
                    string localizedText = Singleton<LocalizationManager>.Instance.GetLocalizedText(key);
                    if (formatArgs != null && !string.IsNullOrEmpty(localizedText))
                    {
                        localizedText = Format(localizedText, formatArgs);
                    }
                    if (!string.IsNullOrEmpty(localizedText) && textComponent.text != localizedText)
                    {
                        textComponent.text = localizedText;
                        return localizedText;
                    }
                }
                return textComponent.text;
            }
            return null;
        }

        private string Format(string text, object[] args)
        {
            try
            {
                return string.Format(text, args);
            }
            catch (FormatException e)
            {
                API.Logger.Warning($"Text of key {key} is not a valid format string ({e.Message}); shown unformatted: {text}");
                return text;
            }
        }
    }
} 