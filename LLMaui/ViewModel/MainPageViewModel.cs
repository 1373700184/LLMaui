using LLama;
using LLama.Common;
using LLMaui.Mvvm;
using System.Windows.Input;
using LLMaui.Helper;
using System.Collections.ObjectModel;
using LLMaui.Models;

namespace LLMaui.ViewModel
{
    public class MainPageViewModel : BaseViewModel
    {
        #region 参数
        public string ainow { get; set; }
        private string _title = "Hello MAUI";
        public string Title
        {
            get => _title;
            set => SetProperty(ref _title, value);
        }


        public ObservableCollection<string> AiModels { get; } = new()
        {
             "Qwen35_2b.gguf",
             "gemma4_2b.gguf"
        };

        private string? _selectedAiModel;
        public string? SelectedAiModel
        {
            get => _selectedAiModel;
            set
            {
                if (SetProperty(ref _selectedAiModel, value) && value is not null)
                {
                    _ = SwitchModelAsync(value);
                }
            }
        }

        private async Task SwitchModelAsync(string modelName)
        {
            var page = Application.Current?.MainPage;
            if (page is null) return;

            IsSwitching = true;
            try
            {
                await Task.Run(() => IniLLama(modelName));
                await page.DisplayAlertAsync("切换模型", ResponseText, "确定");
            }
            finally
            {
                IsSwitching = false;
            }
        }

        private ObservableCollection<AndChatMessage> _messages = new();
        public ObservableCollection<AndChatMessage> Messages
        {
            get => _messages;
            set => SetProperty(ref _messages, value);
        }

        // ✅ 新增：用于输入框的文本
        private string _userInput = string.Empty;
        public string UserInput
        {
            get => _userInput;
            set
            {
                if (SetProperty(ref _userInput, value))
                    SendCommand.RaiseCanExecuteChanged();
            }
        }

        private string _responseText;
        public string ResponseText
        {
            get => _responseText;
            set => SetProperty(ref _responseText, value);
        }

        private bool _isGenerating;
        public bool IsGenerating
        {
            get => _isGenerating;
            set => SetProperty(ref _isGenerating, value);
        }

        private bool _isSwitching;
        public bool IsSwitching
        {
            get => _isSwitching;
            set => SetProperty(ref _isSwitching, value);
        }

        #endregion

        // 【修复1】：将 model 提升为类级别字段，防止被 using 提前释放
        private LLamaWeights _model;
        public LLamaContext Context { get; private set; }
        private InteractiveExecutor _executor;
        private CancellationTokenSource? _cts;

        public RelayCommand SendCommand { get; }
        public ICommand StopCommand { get; }

        public MainPageViewModel()
        {
            _selectedAiModel = "Qwen35_2b.gguf";
            SendCommand = new RelayCommand(async _ => await SendChat(), _ => CanSend());
            StopCommand = new RelayCommand(_ => StopChat());
            IniLLama();
        }

        private bool CanSend() => _executor != null && !string.IsNullOrWhiteSpace(UserInput);

        public void IniLLama(string aimodel= "Qwen35_2b.gguf")
        {
            try
            {
                ainow = aimodel;
                StoragePermissionHelper.RequestAllFilesAccess();

                string downloadPath=@"D:\Downloads"; 
#if ANDROID
                downloadPath = Android.OS.Environment.GetExternalStoragePublicDirectory(Android.OS.Environment.DirectoryDownloads).AbsolutePath;
#endif

                // 【修复2】：使用 Path.Combine 确保跨平台路径拼接绝对正确
                string modelPath = Path.Combine(downloadPath, aimodel);
                Console.WriteLine($"尝试加载模型路径: {modelPath}");

                // 【修复3】：加载前校验文件是否存在，防止闪退
                if (!File.Exists(modelPath))
                {
                    ResponseText = $"❌ 错误：找不到模型文件 \n{modelPath}";
                    return;
                }

                var parameters = new ModelParams(modelPath)
                {
                    ContextSize = 1024,
                    // ⚠️ 移动端注意：Android 上的 GPU 卸载 (Vulkan/OpenCL) 可能不稳定。
                    // 建议先设为 0 (纯 CPU) 确保能跑通，再慢慢增加层数测试。
                    GpuLayerCount = 0, 
                     
                };

                // 【修复4】：绝对不要加 using，让 _model 伴随 ViewModel 存活
                _model = LLamaWeights.LoadFromFile(parameters);
                Context = _model.CreateContext(parameters);
                _executor = new InteractiveExecutor(Context);

                ResponseText = "✅ 模型加载成功！请在下方输入问题。";
                SendCommand.RaiseCanExecuteChanged();
            }
            catch (Exception ex)
            {
                ResponseText = $"❌ 加载模型崩溃: {ex.Message}";
            }
        }

        public void StopChat()
        {
            _cts?.Cancel();
        }

        public async Task SendChat()
        {
            if (string.IsNullOrWhiteSpace(UserInput)) return;

            if (_executor == null)
            {
                if (Application.Current?.MainPage is not null)
                    await Application.Current.MainPage.DisplayAlert("提示", "模型尚未加载，请检查模型文件路径。", "确定");
                return;
            }

            IsGenerating = true;
            _cts = new CancellationTokenSource();
            var token = _cts.Token;

            // 1. 获取并清空用户输入
            string prompt = UserInput;
            UserInput = string.Empty;

            // 2. 添加用户消息到列表 (右侧气泡)
            Messages.Add(new AndChatMessage
            {
                Role = MessageRole.User,
                Content = prompt
            });

            // 3. 创建一个空的 AI 消息占位 (左侧气泡)
            var aiMessage = new AndChatMessage
            {
                Role = MessageRole.Assistant,
                Content = string.Empty
            };
            Messages.Add(aiMessage);

            // 4. 通知 UI 滚动到底部 (通过事件或 Command，见下方 XAML 部分)
            RequestScrollToBottom?.Invoke(this, EventArgs.Empty);

            var inferenceParams = new InferenceParams()
            {
                MaxTokens = 512,
                AntiPrompts = new List<string> { "User:", "\nUser" }
            };

            try
            {
                await Task.Run(async () =>
                {
                    await foreach (var text in _executor.InferAsync(prompt, inferenceParams, token))
                    {
                        token.ThrowIfCancellationRequested();

                        aiMessage.Content += text;

                        OnPropertyChanged(nameof(Messages));

                        if (aiMessage.Content.Length % 10 == 0)
                            RequestScrollToBottom?.Invoke(this, EventArgs.Empty);
                    }
                }, token);
            }
            catch (OperationCanceledException)
            {
                aiMessage.Content += "\n\n[已停止]";
                OnPropertyChanged(nameof(Messages));
            }
            catch (Exception ex)
            {
                aiMessage.Content += $"\n[错误: {ex.Message}]";
            }
            finally
            {
                IsGenerating = false;
                _cts?.Dispose();
                _cts = null;
            }
        }

        // ✅ 新增：用于请求页面滚动的事件
        public event EventHandler RequestScrollToBottom;
    }
}