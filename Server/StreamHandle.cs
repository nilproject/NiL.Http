using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace NiL.Http.Server
{
    internal sealed class StreamHandle
    {
        private sealed class LockHolder : IDisposable
        {
            private object _sync = new object();
            private readonly StreamHandle _streamHandle;

            public LockHolder(StreamHandle streamHandle)
            {
                _streamHandle = streamHandle;
            }

            ~LockHolder()
            {
                Dispose();
            }

            public void Dispose()
            {
                if (_sync == null)
                    return;

                lock (_sync)
                {
                    if (_sync == null)
                        return;

                    _sync = null;
                    GC.SuppressFinalize(this);

                    _streamHandle.unlock();
                }
            }
        }

        private bool _completed;
        private volatile int _locks;
        private volatile StreamHandle _lockedParent;
        private readonly string _label;
        private readonly LinkedList<(StreamHandle handle, TaskCompletionSource task)> _lockAwaiters;

        public StreamHandle(string label = "")
        {
            _label = label;
            _lockAwaiters = new();
        }

        public StreamHandle(StreamHandle parent, string label = "")
            : this(label)
        {
            Parent = parent ?? throw new ArgumentNullException(nameof(parent));
        }

        public StreamHandle Parent { get; set; }
        public bool HasAwaiters => _lockAwaiters.Count != 0;

        public async Task<IDisposable> Lock()
        {
            while (!await awaitLock(this)) ;

            return new LockHolder(this);
        }

        private async Task<bool> awaitLock(StreamHandle handle)
        {
            var parent = Parent;

            if (parent != null)
            {
                if (!await parent.awaitLock(this))
                    return false;

                if (parent != Parent)
                {
                    parent.unlock();
                    return false;
                }
            }

            _lockedParent = parent;

            return await lockSelf(handle);
        }

        private async Task<bool> lockSelf(StreamHandle handle)
        {
            int locks = Interlocked.Increment(ref _locks);

            if (locks == 1)
                return true;

            Interlocked.Decrement(ref _locks);

            var awaiter = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            lock (_lockAwaiters)
            {
                locks = Interlocked.Increment(ref _locks);
                if (locks != 1)
                {
                    Interlocked.Decrement(ref _locks);

                    _lockAwaiters.AddLast((handle, awaiter));
                }
                else
                    return true;
            }

            await awaiter.Task;

            return false;
        }

        private void unlock()
        {
            var lockedParent = _lockedParent;

            if (Interlocked.Decrement(ref _locks) > 0)
                return;

            lockedParent?.unlock();

            lock (_lockAwaiters)
            {
                var awaiter = getAwaiter();
                awaiter.task?.SetResult();
            }
        }

        private (StreamHandle handle, TaskCompletionSource task) getAwaiter()
        {
            if (_lockAwaiters.Count == 0)
                return (null, null);

            for (var c = _lockAwaiters.First; c != null; c = c.Next)
            {
                if (c.Value.handle == this)
                {
                    c.List.Remove(c);
                    return c.Value;
                }
            }

            while (_lockAwaiters.Count > 0 && _lockAwaiters.First.Value.task == null)
                _lockAwaiters.RemoveFirst();

            if (_lockAwaiters.Count == 0)
                return default;

            var t = _lockAwaiters.First.Value;
            _lockAwaiters.RemoveFirst();
            return t;
        }

        public void Done()
        {
            if (_completed)
                return;

            _completed = true;
        }

        public override string ToString() => "Stream Handle (" + (_label ?? "<unnamed>") + ")";
    }
}