using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text;
using EduPlatform.ViewModels;

namespace EduPlatform.Models
{
    public class Lecture : INotifyPropertyChanged
    {
        public int id { get; set; }
        public string? title { get; set; }
        public string? path { get; set; }
        public List<UnitTask> tasks { get; set; } = new List<UnitTask>();

        private string? _status; // 'completed', 'locked', 'opened'
        public string Status
        {
            get => _status!;
            set
            {
                _status = value;
                OnPropertyChanged(nameof(Status));
            }
        }
        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged(string name) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
