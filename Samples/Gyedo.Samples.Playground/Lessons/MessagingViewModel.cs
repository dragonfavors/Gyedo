using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;

namespace Gyedo.Samples.Playground;

public sealed record Postcard;

public partial class Mailbox : Screen, IRecipient<Postcard>
{
    [ObservableProperty] private int count;
    [ObservableProperty] private bool received;

    public Mailbox(string city) => this.DisplayName = city;

    public void Receive(Postcard message)
    {
        this.Received = true;
        this.Count++;
    }
}

public partial class MessagingViewModel : Screen, ILesson
{
    public string Hint => "세 메신저로 엽서를 보내고, 어떤 여행지에 도착하는지 비교해 보세요.";
    public Journal Journal { get; } = new();
    public Mailbox[] Boxes { get; } = [new("제주"), new("부산"), new("서울")];

    [ObservableProperty] private string result = "메신저를 선택하면 수신 결과가 표시됩니다.";

    public MessagingViewModel() => this.DisplayName = "메시지";

    protected override async Task OnInitialActivatedAsync(CancellationToken cancellationToken)
    {
        // 비활성 화면도 한 번 열어야 LongMessenger를 구독합니다.
        await this.Boxes[0].ActivateAsync();
        await this.Boxes[1].ActivateAsync();
        await this.Boxes[1].DeactivateAsync();
        await this.Boxes[2].CloseAsync();
        this.Journal.Write(nameof(OnInitialActivatedAsync), "활성, 비활성, 닫힘 상태의 수신자를 하나씩 준비했습니다.");
    }

    [RelayCommand]
    private void Send(string channel)
    {
        foreach (Mailbox box in this.Boxes) box.Received = false;
        IMessenger messenger = channel switch
        {
            nameof(Messenger) => this.Messenger,
            nameof(LongMessenger) => this.LongMessenger,
            nameof(AlwaysMessenger) => this.AlwaysMessenger,
            _ => throw new ArgumentOutOfRangeException(nameof(channel))
        };
        messenger.Send(new Postcard());
        string[] recipients = this.Boxes.Where(box => box.Received).Select(box => box.DisplayName).ToArray();
        this.Result = $"{channel}  →  {string.Join(", ", recipients)}";
        this.Journal.Write($"{channel}.Send", $"{string.Join(", ", recipients)}에서 엽서를 받았습니다.");
    }

    [RelayCommand]
    private async Task RotateAsync()
    {
        foreach (Mailbox box in this.Boxes)
        {
            switch (box.ScreenState)
            {
                case ScreenState.Active: await box.DeactivateAsync(); break;
                case ScreenState.Deactivated: await box.CloseAsync(); break;
                case ScreenState.Closed: await box.ActivateAsync(); break;
            }
            box.Received = false;
        }
        this.Result = "상태가 바뀌었습니다. 같은 메신저로 다시 보내 보세요.";
        this.Journal.Write(nameof(RotateAsync), "활성 → 비활성 → 닫힘 → 활성 순으로 바꿨습니다.");
    }

    protected override async Task OnClosedAsync()
    {
        foreach (Mailbox box in this.Boxes) await box.CloseAsync();
    }
}
