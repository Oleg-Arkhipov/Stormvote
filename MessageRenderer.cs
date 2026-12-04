using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Windows.Threading;

namespace Stormvote
{
    internal class MessageRenderer
    {
        private readonly ObservableCollection<UpvoteMessage> ObservedMessages;
        private readonly Queue<UpvoteMessage> PendingMessages = new Queue<UpvoteMessage>();

        /// <summary>Paces the message reveal in UI.</summary>
        private readonly DispatcherTimer messageRevealTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(2),
        };

        public MessageRenderer(ObservableCollection<UpvoteMessage> observedMessages)
        {
            ObservedMessages = observedMessages;
            messageRevealTimer.Tick += (_, __) => RevealNextMessage();
        }

        /// <summary>Clears current messages and starts revealing the new ones.</summary>
        public void ShowUpvotes(List<UpvoteMessage> upvoteMessages)
        {
            ObservedMessages.Clear();
            PendingMessages.Clear();

            foreach (UpvoteMessage upvoteMessage in upvoteMessages)
            {
                PendingMessages.Enqueue(upvoteMessage);
            }

            if (PendingMessages.Count == 0)
            {
                messageRevealTimer.Stop();
                return;
            }

            RevealNextMessage();
            if (PendingMessages.Count > 0)
            {
                messageRevealTimer.Start();
            }
        }

        private void RevealNextMessage()
        {
            if (PendingMessages.Count == 0)
            {
                messageRevealTimer.Stop();
                return;
            }

            ObservedMessages.Add(PendingMessages.Dequeue());
        }
    }
}
