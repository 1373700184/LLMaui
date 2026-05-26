using LLMaui.ViewModel;
using System;
using System.Collections.Generic;
using System.Text;

namespace LLMaui.Models
{
    public class AndChatMessage: BaseNotifyPropertyChanged
    {
        public MessageRole _role;
        public MessageRole Role
        {
            get => _role;
            set { 
                SetProperty(ref _role, value);
                OnPropertyChanged(nameof(IsUser));
                OnPropertyChanged(nameof(IsAssistant));
            }
        }

        public string _content;

        public string Content
        {
            get => _content;
            set => SetProperty(ref _content, value);
        }
        public DateTime _timestamp = DateTime.Now;
        public DateTime Timestamp
        {
            get => _timestamp;
            set => SetProperty(ref _timestamp, value);
        }


        // 辅助属性：用于 XAML 样式绑定
        public bool IsUser => Role == MessageRole.User;
        public bool IsAssistant => Role == MessageRole.Assistant;
    }
}
