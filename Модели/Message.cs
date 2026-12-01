using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Text;

namespace EduPlatform.Models
{
    public class Message
    {
        public int Id { get; set; }
        public int SenderId { get; set; }
        public int ReceiverId { get; set; }
        public string Content { get; set; }
        public DateTime Timestamp { get; set; }
        public bool IsRead { get; set; }
        public string FormattedTime => Timestamp.ToString("HH:mm");
        public string StatusColor => IsRead ? "#4CAF50" : "#FFC107"; // Зелёный или Жёлтый
        public bool IsMyMessage
        {
            get
            {
                var current = SessionContext.CurrentUser;
                if (current == null) return false;
                bool match = Equals(this.SenderId, current.id);
                return match;
            }
        }
    }
}
