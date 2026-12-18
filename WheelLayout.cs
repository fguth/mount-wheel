using System;
using System.Collections.Generic;
using System.Linq;

namespace MountSelector
{
    // A single Blish setting holds every mount in clockwise order, including
    // hidden and locked mounts. Bare IDs inherit the pre-1.2 account/manual
    // behavior. A + or - on an ID follows that mount through every swap.
    internal sealed class WheelLayout
    {
        private readonly List<Mount> _order = new List<Mount>();
        private readonly Dictionary<Mount, bool> _choices = new Dictionary<Mount, bool>();
        private readonly IReadOnlyCollection<string> _account;
        internal Mount[] Items { get; }

        internal WheelLayout(string saved, IReadOnlyCollection<string> account, Func<Mount, bool> manual)
        {
            _account = account;
            foreach (var token in (saved ?? "").Split(','))
            {
                if (token.Length == 0) continue;
                bool picked = token[0] == '+' || token[0] == '-';
                var id = picked ? token.Substring(1) : token;
                var mount = Mount.All.FirstOrDefault(m => m.Id == id);
                if (mount == null || _order.Contains(mount)) continue;
                _order.Add(mount);
                if (picked) _choices[mount] = token[0] == '+';
            }
            foreach (var mount in Mount.All)
                if (!_order.Contains(mount)) _order.Add(mount);

            Items = _order.Where(m => CanChoose(m) &&
                (_choices.TryGetValue(m, out var show) ? show : account != null || manual(m))).ToArray();
        }

        internal static bool IsLocked(Mount m, IReadOnlyCollection<string> account) =>
            account != null && !account.Contains(m.Id);
        internal bool CanChoose(Mount m) => !IsLocked(m, _account);
        internal bool Contains(Mount m) => Items.Contains(m);

        private string Save(IEnumerable<Mount> order, Mount toggle = null)
        {
            string Token(Mount m)
            {
                if (m == toggle) return (Contains(m) ? "-" : "+") + m.Id;
                return _choices.TryGetValue(m, out bool show) ? (show ? "+" : "-") + m.Id : m.Id;
            }
            return string.Join(",", order.Select(Token));
        }

        internal string Toggle(Mount m) => Save(_order, CanChoose(m) ? m : null);
        internal string ResetOrder() => Save(Mount.All);

        internal string Swap(Mount a, Mount b)
        {
            if (!Contains(a) || !Contains(b)) return Save(_order);
            return Save(_order.Select(m => m == a ? b : m == b ? a : m));
        }
    }
}
