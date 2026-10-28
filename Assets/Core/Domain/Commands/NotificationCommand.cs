using System;
using Core.Domain.Notifications;
using VitalRouter;

namespace Core.Domain.Commands
{
    public struct AskPermissionNotificationCommand : ICommand
    {
    }
    public struct ScheduleNotificationCommand : ICommand
    {
        public NotificationType Type;
        public TimeSpan Offset;
    }
    
    public struct UnScheduleNotificationCommand : ICommand
    {
        public NotificationType Type;
    }
}