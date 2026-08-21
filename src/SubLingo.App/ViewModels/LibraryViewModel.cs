using System.Collections.ObjectModel;
using SubLingo.Infrastructure;
using SubLingo.Models;
using SubLingo.Services;

namespace SubLingo.ViewModels;

public sealed class LibraryViewModel : ObservableObject
{
    private readonly FlashcardService _service;
    private string _search = string.Empty;
    private Flashcard? _selectedCard;
    public LibraryViewModel(FlashcardService service)
    {
        _service = service;
        RefreshCommand = new AsyncRelayCommand(RefreshAsync);
        DeleteCommand = new AsyncRelayCommand(DeleteAsync, () => SelectedCard is not null);
        UnstarCommand = new AsyncRelayCommand(UnstarAsync, () => SelectedCard is not null);
        SaveMeaningCommand = new AsyncRelayCommand(SaveMeaningAsync, () => SelectedCard is not null);
        _ = RefreshAsync();
    }
    public ObservableCollection<Flashcard> Cards { get; } = [];
    public ObservableCollection<LibraryGroup> Groups { get; } = [];
    public string Search { get => _search; set => Set(ref _search, value); }
    public Flashcard? SelectedCard { get => _selectedCard; set { if (Set(ref _selectedCard, value)) { DeleteCommand.RaiseCanExecuteChanged(); UnstarCommand.RaiseCanExecuteChanged(); SaveMeaningCommand.RaiseCanExecuteChanged(); } } }
    public AsyncRelayCommand RefreshCommand { get; }
    public AsyncRelayCommand DeleteCommand { get; }
    public AsyncRelayCommand UnstarCommand { get; }
    public AsyncRelayCommand SaveMeaningCommand { get; }
    private async Task RefreshAsync()
    {
        Cards.Clear(); foreach (var card in await _service.SearchAsync(Search)) Cards.Add(card);
        Groups.Clear(); foreach (var group in await _service.GetGroupsAsync()) Groups.Add(group);
    }
    private async Task DeleteAsync() { if (SelectedCard is null) return; await _service.DeleteAsync(SelectedCard.Id); await RefreshAsync(); }
    private async Task UnstarAsync() { if (SelectedCard is null) return; await _service.UnstarAsync(SelectedCard.Id); await RefreshAsync(); }
    private async Task SaveMeaningAsync() { if (SelectedCard is null) return; await _service.UpdateMeaningAsync(SelectedCard.Id, SelectedCard.PersianMeaning); await RefreshAsync(); }
}
