using System.Collections.Generic;

namespace SftpViewer.Models
{
    /// <summary>Back / forward stack of visited remote folders.</summary>
    public class NavigationHistory
    {
        private readonly List<string> _entries = new();
        private int _index = -1;

        public bool CanGoBack => _index > 0;

        public bool CanGoForward => _index >= 0 && _index < _entries.Count - 1;

        /// <summary>The entry <paramref name="delta"/> steps away from the current one, or null if there is none.</summary>
        public string? Peek(int delta)
        {
            var next = _index + delta;

            return next < 0 || next >= _entries.Count ? null : _entries[next];
        }

        /// <summary>Makes the entry <paramref name="delta"/> steps away the current one.</summary>
        public void Move(int delta)
        {
            var next = _index + delta;

            if (next >= 0 && next < _entries.Count)
                _index = next;
        }

        /// <summary>Records a new visit, dropping any forward entries. Repeats of the current entry are ignored.</summary>
        public void Record(string path)
        {
            if (_index >= 0 && _index < _entries.Count && _entries[_index] == path)
                return;

            if (_index < _entries.Count - 1)
                _entries.RemoveRange(_index + 1, _entries.Count - _index - 1);

            _entries.Add(path);
            _index = _entries.Count - 1;
        }

        public void Clear()
        {
            _entries.Clear();
            _index = -1;
        }
    }
}
