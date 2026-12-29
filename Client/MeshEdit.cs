using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Bindings;
using UnityEngine.Rendering;

namespace WeaponTweaks.Client
{
    // A model read back from the graphics card, which is the only place the game keeps it, so it can be changed
    internal class MeshEdit
    {
        // What the engine expects for a block of memory
        [StructLayout(LayoutKind.Sequential)]
        private struct NativeSpan
        {
            internal IntPtr Start;
            internal int Length;
        }

        // SubMeshDescriptor, whose own fields cannot be written from here
        [StructLayout(LayoutKind.Sequential)]
        private struct PartLayout
        {
            internal Vector3 Center, Extents;
            internal int Topology, IndexStart, IndexCount, BaseVertex, FirstVertex, VertexCount;
        }

        private readonly VertexAttributeDescriptor[] _attributes;
        private readonly int _stride;
        private byte[] _vertices;

        internal int Count { get; private set; }

        // Triangles, one list per material
        internal List<int>[] Parts { get; private set; }

        internal MeshEdit(Mesh source)
        {
            Count = source.vertexCount;
            _stride = source.GetVertexBufferStride(0);
            _attributes = new VertexAttributeDescriptor[Mesh.GetVertexAttributeCountImpl_Injected(source.m_CachedPtr)];
            for (var i = 0; i < _attributes.Length; i++)
            {
                _attributes[i] = source.GetVertexAttribute(i);
                if (_attributes[i]._stream_k__BackingField != 0)
                {
                    throw new InvalidOperationException("The model keeps its data in several buffers");
                }
            }

            _vertices = Read(Mesh.GetVertexBufferImpl_Injected(source.m_CachedPtr, 0), Count, _stride);

            var parts = new SubMeshDescriptor[source.subMeshCount];
            var indexCount = 0;
            for (var i = 0; i < parts.Length; i++)
            {
                parts[i] = source.GetSubMesh(i);
                indexCount = Math.Max(indexCount, parts[i].indexStart + parts[i].indexCount);
            }

            var wide = source.indexFormat == IndexFormat.UInt32;
            var indices = Read(Mesh.GetIndexBufferImpl_Injected(source.m_CachedPtr), indexCount, wide ? 4 : 2);
            Parts = new List<int>[parts.Length];
            for (var i = 0; i < parts.Length; i++)
            {
                Parts[i] = new List<int>(parts[i].indexCount);
                for (var at = parts[i].indexStart; at < parts[i].indexStart + parts[i].indexCount; at++)
                {
                    Parts[i].Add(parts[i].baseVertex +
                                 (wide ? BitConverter.ToInt32(indices, at * 4) : BitConverter.ToUInt16(indices, at * 2)));
                }
            }
        }

        internal ref Vector3 Position(int vertex) =>
            ref MemoryMarshal.AsRef<Vector3>(_vertices.AsSpan(vertex * _stride, 12));

        // Adds a vertex on the line between two others
        internal int AddBetween(int from, int to, float amount)
        {
            if ((Count + 1) * _stride > _vertices.Length)
            {
                Array.Resize(ref _vertices, _vertices.Length + 256 * _stride);
            }

            var a = _vertices.AsSpan(from * _stride, _stride);
            var b = _vertices.AsSpan(to * _stride, _stride);
            var added = _vertices.AsSpan(Count * _stride, _stride);
            (amount < 0.5f ? a : b).CopyTo(added);

            var offset = 0;
            foreach (var attribute in _attributes)
            {
                var size = Size(attribute._format_k__BackingField);
                for (var i = 0; i < attribute._dimension_k__BackingField; i++, offset += size)
                {
                    if (attribute._format_k__BackingField == VertexAttributeFormat.Float32)
                    {
                        var start = MemoryMarshal.Read<float>(a[offset..]);
                        var value = start + (MemoryMarshal.Read<float>(b[offset..]) - start) * amount;
                        MemoryMarshal.Write(added[offset..], in value);
                    }
                    else if (attribute._format_k__BackingField == VertexAttributeFormat.Float16)
                    {
                        var start = (float)MemoryMarshal.Read<Half>(a[offset..]);
                        var value = (Half)(start + ((float)MemoryMarshal.Read<Half>(b[offset..]) - start) * amount);
                        MemoryMarshal.Write(added[offset..], in value);
                    }
                }
            }

            return Count++;
        }

        // Points a vertex's light and texture direction somewhere else
        internal void SetDirection(int vertex, Vector3 normal, Vector3 tangent)
        {
            var offset = vertex * _stride;
            foreach (var attribute in _attributes)
            {
                var size = Size(attribute._format_k__BackingField);
                var kind = attribute._attribute_k__BackingField;
                if (kind is VertexAttribute.Normal or VertexAttribute.Tangent)
                {
                    var value = kind == VertexAttribute.Normal ? normal : tangent;
                    for (var i = 0; i < 3; i++)
                    {
                        var at = _vertices.AsSpan(offset + i * size);
                        var part = i == 0 ? value.x : i == 1 ? value.y : value.z;
                        if (attribute._format_k__BackingField == VertexAttributeFormat.Float32)
                        {
                            MemoryMarshal.Write(at, in part);
                        }
                        else if (attribute._format_k__BackingField == VertexAttributeFormat.Float16)
                        {
                            var half = (Half)part;
                            MemoryMarshal.Write(at, in half);
                        }
                    }
                }

                offset += size * attribute._dimension_k__BackingField;
            }
        }

        // The model is made of separate surfaces. Gives each vertex the lowest value found on its surface
        internal float[] LowestOnSurface(Func<int, float> value)
        {
            var parent = new int[Count];
            var lowest = new float[Count];
            for (var i = 0; i < Count; i++)
            {
                parent[i] = i;
                lowest[i] = value(i);
            }

            int Root(int vertex)
            {
                while (parent[vertex] != vertex)
                {
                    vertex = parent[vertex] = parent[parent[vertex]];
                }

                return vertex;
            }

            foreach (var part in Parts)
            {
                for (var i = 0; i < part.Count; i++)
                {
                    int a = Root(part[i]), b = Root(part[i % 3 == 2 ? i - 2 : i + 1]);
                    parent[a] = b;
                    lowest[b] = Math.Min(lowest[a], lowest[b]);
                }
            }

            for (var i = 0; i < Count; i++)
            {
                lowest[i] = lowest[Root(i)];
            }

            return lowest;
        }

        private static int Size(VertexAttributeFormat format) => format switch
        {
            VertexAttributeFormat.Float32 or VertexAttributeFormat.UInt32 or VertexAttributeFormat.SInt32 => 4,
            VertexAttributeFormat.UNorm8 or VertexAttributeFormat.SNorm8 or VertexAttributeFormat.UInt8
                or VertexAttributeFormat.SInt8 => 1,
            _ => 2,
        };

        internal int RemoveTriangles(Func<int, int, int, bool> remove)
        {
            var removed = 0;
            foreach (var part in Parts)
            {
                var kept = 0;
                for (var i = 0; i < part.Count; i += 3)
                {
                    if (remove(part[i], part[i + 1], part[i + 2]))
                    {
                        removed++;
                        continue;
                    }

                    part[kept++] = part[i];
                    part[kept++] = part[i + 1];
                    part[kept++] = part[i + 2];
                }

                part.RemoveRange(kept, part.Count - kept);
            }

            return removed;
        }

        // Drops vertices no triangle uses any more
        internal void Compact()
        {
            var moved = new Dictionary<int, int>();
            foreach (var part in Parts)
            {
                for (var i = 0; i < part.Count; i++)
                {
                    if (!moved.TryGetValue(part[i], out var index))
                    {
                        moved[part[i]] = index = moved.Count;
                    }

                    part[i] = index;
                }
            }

            var vertices = new byte[moved.Count * _stride];
            foreach (var (from, to) in moved)
            {
                _vertices.AsSpan(from * _stride, _stride).CopyTo(vertices.AsSpan(to * _stride));
            }

            _vertices = vertices;
            Count = moved.Count;
        }

        // Returns which materials are still in use
        internal int[] DropEmptyParts()
        {
            var used = new List<int>();
            for (var i = 0; i < Parts.Length; i++)
            {
                if (Parts[i].Count > 0)
                {
                    used.Add(i);
                }
            }

            Parts = Array.FindAll(Parts, part => part.Count > 0);
            return used.ToArray();
        }

        internal Bounds Bounds()
        {
            var min = Position(0);
            var max = min;
            for (var i = 1; i < Count; i++)
            {
                var at = Position(i);
                min = new Vector3(Math.Min(min.x, at.x), Math.Min(min.y, at.y), Math.Min(min.z, at.z));
                max = new Vector3(Math.Max(max.x, at.x), Math.Max(max.y, at.y), Math.Max(max.z, at.z));
            }

            return new Bounds((min + max) * 0.5f, max - min);
        }

        internal Mesh Build(string name, Bounds bounds)
        {
            if (Count > ushort.MaxValue || Unsafe.SizeOf<SubMeshDescriptor>() != Unsafe.SizeOf<PartLayout>())
            {
                throw new InvalidOperationException("The model cannot be rebuilt");
            }

            var total = 0;
            foreach (var part in Parts)
            {
                total += part.Count;
            }

            var indices = new byte[total * 2];
            var descriptors = new SubMeshDescriptor[Parts.Length];
            var at = 0;
            for (var i = 0; i < Parts.Length; i++)
            {
                Unsafe.As<SubMeshDescriptor, PartLayout>(ref descriptors[i]) = new PartLayout
                {
                    Center = bounds.center,
                    Extents = bounds.extents,
                    IndexStart = at,
                    IndexCount = Parts[i].Count,
                    VertexCount = Count,
                };
                foreach (var index in Parts[i])
                {
                    BitConverter.TryWriteBytes(indices.AsSpan(at++ * 2), (ushort)index);
                }
            }

            var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertexBufferParams(Count, _attributes);
            mesh.SetIndexBufferParams(total, IndexFormat.UInt16);
            Write(mesh, indices);
            mesh.subMeshCount = descriptors.Length;
            for (var i = 0; i < descriptors.Length; i++)
            {
                mesh.SetSubMesh(i, descriptors[i]);
            }

            mesh.bounds = bounds;
            mesh.UploadMeshData(true);
            return mesh;
        }

        // Takes the engine's own handle. The GraphicsBuffer that Mesh.GetVertexBuffer returns crashes the game when used
        private static unsafe byte[] Read(IntPtr buffer, int count, int stride)
        {
            if (buffer == IntPtr.Zero)
            {
                throw new InvalidOperationException("The model's buffer is not available");
            }

            try
            {
                var available = GraphicsBuffer.get_count_Injected(buffer) * GraphicsBuffer.get_stride_Injected(buffer);
                var data = new byte[count * stride];
                if (available < data.Length)
                {
                    throw new InvalidOperationException($"The model's buffer has {available} bytes, {data.Length} expected");
                }

                fixed (byte* start = data)
                {
                    var span = new NativeSpan { Start = (IntPtr)start, Length = data.Length };
                    GraphicsBuffer.InternalGetData_Injected(buffer, ref Unsafe.As<NativeSpan, ManagedSpanWrapper>(ref span),
                        0, 0, data.Length, 1);
                }

                return data;
            }
            finally
            {
                GraphicsBuffer.DestroyBuffer_Injected(buffer);
            }
        }

        private unsafe void Write(Mesh mesh, byte[] indices)
        {
            fixed (byte* start = _vertices)
            {
                var span = new NativeSpan { Start = (IntPtr)start, Length = Count * _stride };
                Mesh.InternalSetVertexBufferDataFromArray_Injected(mesh.m_CachedPtr, 0,
                    ref Unsafe.As<NativeSpan, ManagedSpanWrapper>(ref span), 0, 0, span.Length, 1, MeshUpdateFlags.Default);
            }

            fixed (byte* start = indices)
            {
                var span = new NativeSpan { Start = (IntPtr)start, Length = indices.Length };
                Mesh.InternalSetIndexBufferDataFromArray_Injected(mesh.m_CachedPtr,
                    ref Unsafe.As<NativeSpan, ManagedSpanWrapper>(ref span), 0, 0, span.Length, 1, MeshUpdateFlags.Default);
            }
        }
    }
}
