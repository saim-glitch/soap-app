using System;
using System.Collections.Generic;
using UnityEngine;

namespace SoapStudio
{
    /// <summary>
    /// Fixed-capacity pool. When the pool is exhausted the oldest live object is
    /// recycled, so piles of soap pieces never grow past the memory budget.
    /// </summary>
    public sealed class ObjectPool<T> where T : Component
    {
        readonly Func<T> factory;
        readonly Action<T> onGet;
        readonly Action<T> onRelease;
        readonly Stack<T> free = new Stack<T>();
        readonly LinkedList<T> live = new LinkedList<T>();
        readonly int capacity;
        int created;

        public int LiveCount { get { return live.Count; } }
        /// <summary>Live objects, oldest first. A LinkedList so foreach does not allocate.</summary>
        public LinkedList<T> Live { get { return live; } }

        /// <summary>When the pool is full, only objects this accepts are recycled (oldest first).</summary>
        public Func<T, bool> CanRecycle;

        public ObjectPool(Func<T> factory, int capacity, Action<T> onGet = null, Action<T> onRelease = null)
        {
            this.factory = factory;
            this.capacity = Mathf.Max(1, capacity);
            this.onGet = onGet;
            this.onRelease = onRelease;
        }

        public void Prewarm(int count)
        {
            count = Mathf.Min(count, capacity);
            while (created < count)
            {
                var item = factory();
                created++;
                item.gameObject.SetActive(false);
                free.Push(item);
            }
        }

        public T Get()
        {
            T item;
            if (free.Count > 0) item = free.Pop();
            else if (created < capacity) { item = factory(); created++; }
            else
            {
                LinkedListNode<T> node = live.First;
                if (CanRecycle != null)
                    while (node != null && !CanRecycle(node.Value)) node = node.Next;
                if (node == null) node = live.First;
                item = node.Value;
                live.Remove(node);
                if (onRelease != null) onRelease(item);
            }
            live.AddLast(item);
            item.gameObject.SetActive(true);
            if (onGet != null) onGet(item);
            return item;
        }

        public void Release(T item)
        {
            if (item == null) return;
            if (!live.Remove(item)) return;
            if (onRelease != null) onRelease(item);
            item.gameObject.SetActive(false);
            free.Push(item);
        }

        public void ReleaseAll()
        {
            while (live.Count > 0)
            {
                var item = live.First.Value;
                live.RemoveFirst();
                if (item == null) continue;
                if (onRelease != null) onRelease(item);
                item.gameObject.SetActive(false);
                free.Push(item);
            }
        }
    }
}
