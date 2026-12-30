using CommunityToolkit.Mvvm.ComponentModel;
using System.Text.Json.Serialization;
using ATLab.Enums;
using ATLab.Helpers;

namespace ATLab.Models;

/// <summary>
/// Response processing settings of a step (skip, length, mask), plus the last processed response for the editor.
/// </summary>
public partial class ResponseMask : ObservableObject
{
    [ObservableProperty]
    private string _mask = string.Empty;

    [ObservableProperty]
    private int _length;
    
    [ObservableProperty]
    private int _skip;
    
    [ObservableProperty] 
    private ResponseDisplayMode _responseDisplayMode = ResponseDisplayMode.ASCII;

    /// <summary>False if the step uses the response as it is; stored as IsCustomResponseMask of the step.</summary>
    [ObservableProperty]
    [property: JsonIgnore]
    private bool _isEnabled = true;

    [ObservableProperty]
    [property: JsonIgnore]
    private string _originalResponse = string.Empty;

    [ObservableProperty]
    [property: JsonIgnore]
    private string _processedInput = string.Empty;

    /// <summary>The value of the response, or why there is none.</summary>
    [ObservableProperty]
    [property: JsonIgnore]
    private string _result = string.Empty;

    [ObservableProperty]
    [property: JsonIgnore]
    private byte[]? _rawOriginal;

    [ObservableProperty] 
    [property: JsonIgnore]
    private byte[]? _rawProcessed;
    
    public ResponseMask()
    {
        
    }

    // The preview follows every change, also in the other selected steps
    partial void OnMaskChanged(string value) => ResponseProcessor.UpdatePreview(this);
    partial void OnLengthChanged(int value) => ResponseProcessor.UpdatePreview(this);
    partial void OnSkipChanged(int value) => ResponseProcessor.UpdatePreview(this);
    partial void OnIsEnabledChanged(bool value) => ResponseProcessor.UpdatePreview(this);
    partial void OnResponseDisplayModeChanged(ResponseDisplayMode value) => ResponseProcessor.UpdateDisplayedData(this);

    /// <summary>Removes the last response from the editor's preview.</summary>
    public void ClearResponse()
    {
        RawOriginal = null;
        RawProcessed = null;
        OriginalResponse = string.Empty;
        ProcessedInput = string.Empty;
        Result = string.Empty;
    }
    
    public ResponseMask(ResponseMask other)
    {
        Mask = other.Mask;
        Length = other.Length;
        Skip = other.Skip;
        ResponseDisplayMode = other.ResponseDisplayMode;
    }
}