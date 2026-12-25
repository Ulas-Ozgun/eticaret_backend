using System.Collections.Concurrent;

namespace bitirme_projesi.Services
{
    public class RegisterChallengeService
    {
        private readonly ConcurrentDictionary<string, Challenge> _items = new();

        public (string Id, string Question) Create()
        {
            Cleanup();
            var left = Random.Shared.Next(2, 10);
            var right = Random.Shared.Next(1, 9);
            var id = Guid.NewGuid().ToString("N");
            _items[id] = new Challenge(left + right, DateTime.UtcNow.AddMinutes(10));
            return (id, $"{left} + {right} kaç eder?");
        }

        public bool Consume(string? id, string? answer)
        {
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(answer))
                return false;

            if (!_items.TryRemove(id, out var challenge))
                return false;

            if (challenge.ExpiresAt < DateTime.UtcNow)
                return false;

            return int.TryParse(answer.Trim(), out var value) && value == challenge.Answer;
        }

        private void Cleanup()
        {
            var now = DateTime.UtcNow;
            foreach (var pair in _items)
            {
                if (pair.Value.ExpiresAt < now)
                    _items.TryRemove(pair.Key, out _);
            }
        }

        private sealed record Challenge(int Answer, DateTime ExpiresAt);
    }
}
