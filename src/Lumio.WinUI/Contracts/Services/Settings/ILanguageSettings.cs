// Copyright (c) hippieZhou. All rights reserved.

namespace Lumio.WinUI.Contracts.Services.Settings;

public record LanguageItem(string Code, string DisplayName);

public interface ILanguageSettings
{
    public IReadOnlyList<LanguageItem> Languages
    {
        get;
    }
    public LanguageItem Language
    {
        get;
    }
    public Task InitializeAsync();
    public Task SetRequestedLanguageAsync();
    public Task SetLanguageAsync(LanguageItem lang);
}
