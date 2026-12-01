using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text;
using EduPlatform.ViewModels;

namespace EduPlatform.Models
{
    public class UnitTask : INotifyPropertyChanged
    {
        public enum TaskType { Auto, Creative }
        public int id { get; set; }
        public int lecture_id { get; set; }
        public string? title { get; set; }
        public string? type { get; set; }
        public string? path { get; set; }
        public string? tests_path { get; set; }
        public string? description { get; set; }

        private string? _status;
        public string Status
        {
            get => _status!;
            set
            {
                _status = value;
                OnPropertyChanged(nameof(Status));
            }
        }
        private int _attempts;
        public int Attempts
        {
            get => _attempts;
            set
            {
                _attempts = value;
                OnPropertyChanged(nameof(Attempts));
            }
        }
        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged(string name) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
