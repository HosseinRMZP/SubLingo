using System.Collections.ObjectModel;
using SubLingo.Infrastructure;
using SubLingo.Models;

namespace SubLingo.ViewModels;

public sealed class OverlayViewModel
{
    public OverlayViewModel(OverlayRequestEventArgs request, Func<ImportantItem, Task<long>> star)
    {
        OriginalText = request.Translation.OriginalText;
        PersianTranslation = request.Translation.PersianTranslation;
        Items = new ObservableCollection<OverlayItemViewModel>(request.Translation.ImportantItems.Select(i => new OverlayItemViewModel(i, star)));
    }
    public string OriginalText { get; }
    public string PersianTranslation { get; }
    public ObservableCollection<OverlayItemViewModel> Items { get; }
}

public sealed class OverlayItemViewModel : ObservableObject
{
    private readonly ImportantItem _item;
    private bool _starred;
    public OverlayItemViewModel(ImportantItem item, Func<ImportantItem, Task<long>> star)
    {
        _item = item; _starred = item.IsStarred;
        StarCommand = new AsyncRelayCommand(async () => { if (_starred) return; await star(_item); IsStarred = true; });
    }
    public string Text => _item.Text;
    public string Meaning => _item.Meaning;
    public string Type => _item.Type.ToString();
    public bool IsStarred { get => _starred; private set { if (Set(ref _starred, value)) Raise(nameof(StarGlyph)); } }
    public string StarGlyph => IsStarred ? "★" : "☆";
    public AsyncRelayCommand StarCommand { get; }
}
