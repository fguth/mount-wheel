using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Blish_HUD.Modules.Managers;
using Gw2Sharp.WebApi.V2.Models;

namespace MountSelector
{
    // Blish handles account selection and permissions. Keep only the active
    // account's mount IDs and Combat Launch status, in memory.
    internal sealed class MountUnlocks : IDisposable
    {
        private readonly Gw2ApiManager _api;
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private TimeSpan _nextRead;
        private Task<IReadOnlyCollection<string>> _pending;
        private Task<bool?> _masteries;
        private IReadOnlyCollection<string> _current;
        private bool? _combatLaunch;
        private bool _readMounts, _readMasteries;
        private CancellationTokenSource _cancel;
        private int _tokenChanged;
        private bool _disposed;

        // Null means use the manual list. An empty response is a valid account.
        internal IReadOnlyCollection<string> Current => Volatile.Read(ref _tokenChanged) == 0 ? _current : null;
        internal bool? CombatLaunch => Volatile.Read(ref _tokenChanged) == 0 ? _combatLaunch : null;

        internal MountUnlocks(Gw2ApiManager api)
        {
            _api = api;
            _api.SubtokenUpdated += TokenChanged;
        }

        // Blish can renew its subtoken on a worker thread. Publish results only
        // from the update loop and discard any request for the old account.
        private void TokenChanged(object sender, EventArgs e) => Interlocked.Exchange(ref _tokenChanged, 1);

        internal void Update()
        {
            if (_disposed) return;
            // Revoking access can clear the subtoken without raising the event.
            bool account = _api.HasSubtoken && _api.HasPermission(TokenPermission.Account);
            bool mounts = account && _api.HasPermission(TokenPermission.Unlocks);
            bool masteries = account && _api.HasPermission(TokenPermission.Progression);
            if (Interlocked.Exchange(ref _tokenChanged, 0) != 0 || mounts != _readMounts || masteries != _readMasteries)
            {
                Reset();
                _readMounts = mounts;
                _readMasteries = masteries;
            }
            if (!mounts && !masteries) return;

            // Publish each result as it arrives. A slow or failed mastery
            // request must never hold up the player's mount list.
            if (_pending != null && _pending.IsCompleted)
            {
                var result = _pending.GetAwaiter().GetResult();
                _pending = null;
                // Keep known unlocks through a transient outage on this account.
                if (result != null) _current = result;
                else _nextRead = _clock.Elapsed + TimeSpan.FromMinutes(1);
            }
            if (_masteries != null && _masteries.IsCompleted)
            {
                var result = _masteries.GetAwaiter().GetResult();
                _masteries = null;
                if (result.HasValue) _combatLaunch = result;
                else _nextRead = _clock.Elapsed + TimeSpan.FromMinutes(1);
            }
            if (_pending != null || _masteries != null) return;
            _cancel?.Dispose();
            _cancel = null;

            if (_clock.Elapsed < _nextRead) return;
            _nextRead = _clock.Elapsed + TimeSpan.FromMinutes(5);
            _cancel = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            if (mounts) _pending = ReadAsync(_cancel.Token);
            if (masteries) _masteries = ReadCombatLaunchAsync(_cancel.Token);
        }

        private async Task<IReadOnlyCollection<string>> ReadAsync(CancellationToken cancellation)
        {
            try
            {
                var types = await _api.Gw2ApiClient.V2.Account.Mounts.Types.GetAsync(cancellation).ConfigureAwait(false);
                return new HashSet<string>(types, StringComparer.OrdinalIgnoreCase);
            }
            catch (Exception)
            {
                // API access is optional. Never expose a request or token in the HUD.
                return null;
            }
        }

        private async Task<bool?> ReadCombatLaunchAsync(CancellationToken cancellation)
        {
            try
            {
                var tracks = await _api.Gw2ApiClient.V2.Account.Masteries.GetAsync(cancellation).ConfigureAwait(false);
                // /v2/account/masteries uses zero-based levels. Combat Launch
                // is the fifth tier of Flight Training (/v2/masteries/36).
                return tracks.Any(track => track.Id == 36 && track.Level >= 4);
            }
            catch (Exception)
            {
                // Missing information does not prove the mastery is locked.
                return null;
            }
        }

        private void Reset()
        {
            _cancel?.Cancel();
            _cancel?.Dispose();
            _cancel = null;
            _pending = null;
            _masteries = null;
            _current = null;
            _combatLaunch = null;
            _nextRead = TimeSpan.Zero;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _api.SubtokenUpdated -= TokenChanged;
            Reset();
        }
    }
}
