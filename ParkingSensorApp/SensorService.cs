using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using System.Threading.Tasks;
using Windows.Graphics.DirectX;
using Windows.Perception;
using Windows.Perception.Spatial;
using Windows.Perception.Spatial.Surfaces;
using Windows.Storage.Streams;
using Windows.UI.Xaml;

namespace ParkingSensorApp
{
    public class SensorService
    {
        private const float ObservationRadiusMeters = 5.0f;
        private const double TriangleDensity = 1000.0;
        private const int MaximumProjectedPoints = 180;
        private const float DistanceHorizontalHalfFovTangent = 0.2679492f;
        private const float DistanceVerticalHalfFovTangent = 0.176327f;
        private const int DistanceSmoothingWindowSize = 3;

        private readonly Action<string> _statusCallback;
        private readonly Action<IReadOnlyList<Vector2>> _pointCloudCallback;
        private readonly DispatcherTimer _timer;
        private readonly Queue<float> _distanceSamples = new Queue<float>();
        private SpatialLocator _spatialLocator;
        private SpatialSurfaceObserver _surfaceObserver;
        private SpatialLocatorAttachedFrameOfReference _headFrame;
        private bool _started;
        private bool _isReading;
        private int _measurementCount;
        private DateTime _lastProgressLogUtc;

        public SensorService(Action<string> statusCallback)
            : this(statusCallback, null)
        {
        }

        public SensorService(
            Action<string> statusCallback,
            Action<IReadOnlyList<Vector2>> pointCloudCallback)
        {
            _statusCallback = statusCallback;
            _pointCloudCallback = pointCloudCallback;
            _timer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(1)
            };
            _timer.Tick += async (s, e) => await OnTick();
        }

        public void Start()
        {
            if (_started)
            {
                AppLogger.Warning("Sensor", "Start was requested while spatial mapping was already running.");
                return;
            }

            _started = true;
            AppLogger.Info("Sensor", "Starting spatial mapping sensor service.");
            _ = StartAsync();
        }

        public void Stop()
        {
            _timer.Stop();
            _spatialLocator = null;
            _surfaceObserver = null;
            _headFrame = null;
            _started = false;
            AppLogger.Info("Sensor", "Spatial mapping sensor service stopped.");
            _statusCallback?.Invoke("Sensor stopped.");
        }

        private async Task StartAsync()
        {
            try
            {
                AppLogger.Info("Sensor", "Requesting spatial mapping access.");
                var access = await SpatialSurfaceObserver.RequestAccessAsync();
                if (access != SpatialPerceptionAccessStatus.Allowed)
                {
                    _started = false;
                    AppLogger.Warning("Sensor", $"Spatial mapping access was not allowed: {access}.");
                    _statusCallback?.Invoke($"Spatial mapping access was not allowed: {access}.");
                    return;
                }

                _spatialLocator = SpatialLocator.GetDefault();
                if (_spatialLocator == null)
                {
                    _started = false;
                    AppLogger.Error("Sensor", "The HoloLens spatial locator is unavailable.");
                    _statusCallback?.Invoke("The HoloLens spatial locator is unavailable.");
                    return;
                }

                _headFrame = _spatialLocator.CreateAttachedFrameOfReferenceAtCurrentHeading();
                _surfaceObserver = new SpatialSurfaceObserver();
                UpdateObservationVolume();
                _timer.Start();
                AppLogger.Info(
                    "Sensor",
                    $"Spatial mapping started. ObservationRadiusMeters={ObservationRadiusMeters}; TriangleDensity={TriangleDensity}.");
                _statusCallback?.Invoke("Spatial mapping started; measuring surfaces ahead...");
                await OnTick();
            }
            catch (Exception ex)
            {
                _started = false;
                AppLogger.Critical("Sensor", "Failed to start spatial mapping.", ex);
                _statusCallback?.Invoke($"Failed to start spatial mapping: {ex.Message}");
            }
        }

        private async Task OnTick()
        {
            if (!_started || _isReading || _spatialLocator == null || _surfaceObserver == null || _headFrame == null)
            {
                return;
            }

            _isReading = true;
            var stopwatch = Stopwatch.StartNew();
            try
            {
                _headFrame = _spatialLocator.CreateAttachedFrameOfReferenceAtCurrentHeading();
                var timestamp = PerceptionTimestampHelper.FromHistoricalTargetTime(DateTimeOffset.Now);
                var headCoordinateSystem = _headFrame.GetStationaryCoordinateSystemAtTimestamp(timestamp);
                if (headCoordinateSystem == null)
                {
                    AppLogger.Warning("Sensor", "Could not obtain the current HoloLens coordinate system.");
                    _statusCallback?.Invoke("The current HoloLens position is unavailable.");
                    return;
                }

                var now = DateTime.UtcNow;
                var logProgress = _measurementCount == 0 || now - _lastProgressLogUtc >= TimeSpan.FromSeconds(5);
                if (logProgress)
                {
                    AppLogger.Info("Sensor", "Measurement tick started.");
                    _lastProgressLogUtc = now;
                }

                UpdateObservationVolume(headCoordinateSystem);
                var nearestDistance = double.PositiveInfinity;
                var observedSurfaces = _surfaceObserver.GetObservedSurfaces();
                var surfaces = observedSurfaces.Values;
                var projectedPoints = new List<Vector2>(MaximumProjectedPoints);
                var pointsPerSurface = Math.Max(1, MaximumProjectedPoints / Math.Max(1, observedSurfaces.Count));
                var computedMeshes = 0;
                var vertexCount = 0;
                var triangleCount = 0;
                var invalidTriangleCount = 0;
                var unsupportedIndexBufferCount = 0;
                var r16IndexBufferCount = 0;
                var r32IndexBufferCount = 0;
                var r16NormalizedPositionBufferCount = 0;
                var r32PositionBufferCount = 0;
                var r32Position4BufferCount = 0;
                var unsupportedPositionBufferCount = 0;

                var meshOptions = new SpatialSurfaceMeshOptions
                {
                    VertexPositionFormat = GetSupportedVertexPositionFormat()
                };
                var requestedIndexFormat = GetSupportedTriangleIndexFormat(meshOptions);
                meshOptions.TriangleIndexFormat = requestedIndexFormat;
                _statusCallback?.Invoke($"Measuring {observedSurfaces.Count} surface(s) ahead...");

                foreach (var surface in surfaces)
                {
                    var mesh = await surface.TryComputeLatestMeshAsync(TriangleDensity, meshOptions);
                    if (mesh == null)
                    {
                        AppLogger.Warning("Sensor", $"Surface {surface.Id} returned no mesh.");
                        continue;
                    }

                    computedMeshes++;
                    var transform = mesh.CoordinateSystem.TryGetTransformTo(headCoordinateSystem);
                    if (!transform.HasValue)
                    {
                        AppLogger.Warning("Sensor", $"Could not transform surface {surface.Id} to the current head coordinate system.");
                        continue;
                    }

                    var vertexBuffer = mesh.VertexPositions;
                    var indexBuffer = mesh.TriangleIndices;
                    if (vertexBuffer.Format == DirectXPixelFormat.R32G32B32Float)
                    {
                        r32PositionBufferCount++;
                    }
                    else if (vertexBuffer.Format == DirectXPixelFormat.R32G32B32A32Float)
                    {
                        r32Position4BufferCount++;
                    }
                    else if (vertexBuffer.Format == DirectXPixelFormat.R16G16B16A16IntNormalized)
                    {
                        r16NormalizedPositionBufferCount++;
                    }

                    var positionSize = GetPositionSize(vertexBuffer.Format);
                    if (positionSize == 0 || vertexBuffer.Stride < positionSize)
                    {
                        unsupportedPositionBufferCount++;
                        continue;
                    }

                    vertexCount += (int)vertexBuffer.ElementCount;
                    var vertices = new Vector3[vertexBuffer.ElementCount];
                    var sampleStride = Math.Max(
                        1,
                        (vertices.Length + pointsPerSurface - 1) / pointsPerSurface);
                    using (var reader = DataReader.FromBuffer(vertexBuffer.Data))
                    {
                        for (var i = 0; i < vertices.Length; i++)
                        {
                            var meshSpaceVertex = ReadVertexPosition(reader, vertexBuffer);
                            var scaledVertex = Vector3.Multiply(meshSpaceVertex, mesh.VertexPositionScale);
                            var headSpaceVertex = Vector3.Transform(scaledVertex, transform.Value);
                            vertices[i] = headSpaceVertex;
                            if (i % sampleStride == 0 &&
                                projectedPoints.Count < MaximumProjectedPoints &&
                                TryProjectVertex(headSpaceVertex, out var projectedPoint))
                            {
                                projectedPoints.Add(projectedPoint);
                            }
                        }
                    }

                    using (var reader = DataReader.FromBuffer(indexBuffer.Data))
                    {
                        if (indexBuffer.Format == DirectXPixelFormat.R16UInt)
                        {
                            r16IndexBufferCount++;
                        }
                        else if (indexBuffer.Format == DirectXPixelFormat.R32UInt)
                        {
                            r32IndexBufferCount++;
                        }

                        var indexSize = GetIndexSize(indexBuffer.Format);
                        var indexStride = indexBuffer.Stride;
                        if (indexSize == 0 || indexStride < indexSize)
                        {
                            unsupportedIndexBufferCount++;
                            continue;
                        }

                        while (reader.UnconsumedBufferLength >= 3 * indexStride)
                        {
                            var a = ReadTriangleIndex(reader, indexBuffer.Format, indexStride, indexSize);
                            var b = ReadTriangleIndex(reader, indexBuffer.Format, indexStride, indexSize);
                            var c = ReadTriangleIndex(reader, indexBuffer.Format, indexStride, indexSize);
                            if (a >= vertices.Length || b >= vertices.Length || c >= vertices.Length)
                            {
                                invalidTriangleCount++;
                                continue;
                            }

                            triangleCount++;
                            var closestPoint = ClosestPointOnTriangle(Vector3.Zero, vertices[a], vertices[b], vertices[c]);
                            if (!IsInDistanceCone(closestPoint))
                            {
                                continue;
                            }

                            var distance = closestPoint.Length();
                            if (distance < nearestDistance)
                            {
                                nearestDistance = distance;
                            }
                        }
                    }
                }

                var filteredDistance = double.IsPositiveInfinity(nearestDistance)
                    ? double.PositiveInfinity
                    : SmoothDistance((float)nearestDistance);
                if (double.IsPositiveInfinity(nearestDistance))
                {
                    _distanceSamples.Clear();
                }

                _pointCloudCallback?.Invoke(projectedPoints);
                stopwatch.Stop();
                if (logProgress)
                {
                    AppLogger.Info(
                        "Sensor",
                        $"Measurement completed. Surfaces={observedSurfaces.Count}; Meshes={computedMeshes}; Vertices={vertexCount}; Triangles={triangleCount}; InvalidTriangles={invalidTriangleCount}; PositionBuffersR16Normalized={r16NormalizedPositionBufferCount}; PositionBuffersR32={r32PositionBufferCount}; PositionBuffersR32x4={r32Position4BufferCount}; UnsupportedPositionBuffers={unsupportedPositionBufferCount}; IndexBuffersR16={r16IndexBufferCount}; IndexBuffersR32={r32IndexBufferCount}; UnsupportedIndexBuffers={unsupportedIndexBufferCount}; RequestedPositionFormat={meshOptions.VertexPositionFormat}; RequestedIndexFormat={requestedIndexFormat}; RawNearestForwardMeters={(double.IsPositiveInfinity(nearestDistance) ? "none" : nearestDistance.ToString("F3"))}; FilteredNearestForwardMeters={(double.IsPositiveInfinity(filteredDistance) ? "none" : filteredDistance.ToString("F3"))}; ElapsedMs={stopwatch.ElapsedMilliseconds}.");
                    if (invalidTriangleCount > 0)
                    {
                        AppLogger.Warning("Sensor", $"Ignored {invalidTriangleCount} triangles with indices outside their vertex buffers.");
                    }
                    if (unsupportedIndexBufferCount > 0)
                    {
                        AppLogger.Warning("Sensor", $"Skipped {unsupportedIndexBufferCount} mesh index buffers with unsupported formats or strides.");
                    }
                    if (unsupportedPositionBufferCount > 0)
                    {
                        AppLogger.Warning("Sensor", $"Skipped {unsupportedPositionBufferCount} mesh position buffers with unsupported formats or strides.");
                    }
                }
                _measurementCount++;

                if (double.IsPositiveInfinity(filteredDistance))
                {
                    var message = unsupportedIndexBufferCount > 0
                        ? "Spatial mesh index format is unsupported; see the app log."
                        : unsupportedPositionBufferCount > 0
                            ? "Spatial mesh vertex format is unsupported; see the app log."
                            : observedSurfaces.Count == 0
                                ? "No spatial mesh is available yet. Look around to map your surroundings."
                                : "No mapped surface ahead in view. Face a solid surface.";
                    _statusCallback?.Invoke(message);
                }
                else if (filteredDistance < 0.5)
                {
                    _statusCallback?.Invoke($"*** NEAREST SURFACE AHEAD: {filteredDistance:F2} m ***");
                }
                else if (filteredDistance < 1.0)
                {
                    _statusCallback?.Invoke($"Caution: surface ahead at {filteredDistance:F2} m");
                }
                else
                {
                    _statusCallback?.Invoke($"Nearest mapped surface ahead: {filteredDistance:F2} m");
                }
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                AppLogger.Error("Sensor", $"Spatial mapping measurement failed after {stopwatch.ElapsedMilliseconds} ms.", ex);
                _pointCloudCallback?.Invoke(new List<Vector2>());
                _statusCallback?.Invoke($"Spatial mapping measurement failed: {ex.Message}");
            }
            finally
            {
                _isReading = false;
            }
        }

        private static DirectXPixelFormat GetSupportedVertexPositionFormat()
        {
            var supportsThreeComponentFormat = false;
            var supportsFourComponentFormat = false;
            var supportsNormalizedFourComponentFormat = false;
            foreach (var format in SpatialSurfaceMeshOptions.SupportedVertexPositionFormats)
            {
                supportsThreeComponentFormat |= format == DirectXPixelFormat.R32G32B32Float;
                supportsFourComponentFormat |= format == DirectXPixelFormat.R32G32B32A32Float;
                supportsNormalizedFourComponentFormat |= format == DirectXPixelFormat.R16G16B16A16IntNormalized;
            }

            if (supportsNormalizedFourComponentFormat)
            {
                return DirectXPixelFormat.R16G16B16A16IntNormalized;
            }

            if (supportsFourComponentFormat)
            {
                return DirectXPixelFormat.R32G32B32A32Float;
            }
            if (supportsThreeComponentFormat)
            {
                return DirectXPixelFormat.R32G32B32Float;
            }

            throw new InvalidOperationException("The spatial mapping system supports no recognized vertex position format.");
        }

        private static uint GetPositionSize(DirectXPixelFormat format)
        {
            if (format == DirectXPixelFormat.R16G16B16A16IntNormalized)
            {
                return 4 * sizeof(short);
            }
            if (format == DirectXPixelFormat.R32G32B32Float)
            {
                return 3 * sizeof(float);
            }
            if (format == DirectXPixelFormat.R32G32B32A32Float)
            {
                return 4 * sizeof(float);
            }

            return 0;
        }

        private static Vector3 ReadVertexPosition(DataReader reader, SpatialSurfaceMeshBuffer vertexBuffer)
        {
            if (vertexBuffer.Format == DirectXPixelFormat.R16G16B16A16IntNormalized)
            {
                var x = ReadNormalizedInt16(reader);
                var y = ReadNormalizedInt16(reader);
                var z = ReadNormalizedInt16(reader);
                reader.ReadInt16();
                if (vertexBuffer.Stride > GetPositionSize(vertexBuffer.Format))
                {
                    reader.ReadBuffer(vertexBuffer.Stride - GetPositionSize(vertexBuffer.Format));
                }

                return new Vector3(x, y, z);
            }

            var position = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            if (vertexBuffer.Format == DirectXPixelFormat.R32G32B32A32Float)
            {
                reader.ReadSingle();
            }

            if (vertexBuffer.Stride > GetPositionSize(vertexBuffer.Format))
            {
                reader.ReadBuffer(vertexBuffer.Stride - GetPositionSize(vertexBuffer.Format));
            }

            return position;
        }

        private static float ReadNormalizedInt16(DataReader reader)
        {
            return Math.Max(-1.0f, reader.ReadInt16() / 32767.0f);
        }

        private static DirectXPixelFormat GetSupportedTriangleIndexFormat(SpatialSurfaceMeshOptions meshOptions)
        {
            var supports16Bit = false;
            var supports32Bit = false;
            foreach (var format in SpatialSurfaceMeshOptions.SupportedTriangleIndexFormats)
            {
                supports16Bit |= format == DirectXPixelFormat.R16UInt;
                supports32Bit |= format == DirectXPixelFormat.R32UInt;
            }

            if (supports16Bit)
            {
                return DirectXPixelFormat.R16UInt;
            }
            if (supports32Bit)
            {
                return DirectXPixelFormat.R32UInt;
            }

            throw new InvalidOperationException("The spatial mapping system supports no recognized triangle index format.");
        }

        private static uint GetIndexSize(DirectXPixelFormat format)
        {
            if (format == DirectXPixelFormat.R16UInt)
            {
                return sizeof(ushort);
            }
            if (format == DirectXPixelFormat.R32UInt)
            {
                return sizeof(uint);
            }

            return 0;
        }

        private static uint ReadTriangleIndex(
            DataReader reader,
            DirectXPixelFormat format,
            uint stride,
            uint indexSize)
        {
            var index = format == DirectXPixelFormat.R16UInt
                ? reader.ReadUInt16()
                : reader.ReadUInt32();
            if (stride > indexSize)
            {
                reader.ReadBuffer(stride - indexSize);
            }

            return index;
        }

        private static bool TryProjectVertex(Vector3 point, out Vector2 projectedPoint)
        {
            return TryProjectVertex(point, 0.15f, out projectedPoint);
        }

        private static bool TryProjectVertex(Vector3 point, float minimumDepth, out Vector2 projectedPoint)
        {
            const float horizontalHalfFovTangent = 0.5773503f;
            const float verticalHalfFovTangent = 0.3639702f;
            var depth = -point.Z;
            if (depth < minimumDepth || depth > ObservationRadiusMeters)
            {
                projectedPoint = Vector2.Zero;
                return false;
            }

            var x = 0.5f + point.X / (depth * 2 * horizontalHalfFovTangent);
            var y = 0.5f - point.Y / (depth * 2 * verticalHalfFovTangent);
            if (x < 0 || x > 1 || y < 0 || y > 1)
            {
                projectedPoint = Vector2.Zero;
                return false;
            }

            projectedPoint = new Vector2(x, y);
            return true;
        }

        private static bool IsInDistanceCone(Vector3 point)
        {
            var depth = -point.Z;
            return depth >= 0.02f &&
                   depth <= ObservationRadiusMeters &&
                   Math.Abs(point.X) <= depth * DistanceHorizontalHalfFovTangent &&
                   Math.Abs(point.Y) <= depth * DistanceVerticalHalfFovTangent;
        }

        private float SmoothDistance(float measuredDistance)
        {
            _distanceSamples.Enqueue(measuredDistance);
            while (_distanceSamples.Count > DistanceSmoothingWindowSize)
            {
                _distanceSamples.Dequeue();
            }

            var sortedSamples = _distanceSamples.ToArray();
            Array.Sort(sortedSamples);
            return sortedSamples[(sortedSamples.Length - 1) / 2];
        }

        private void UpdateObservationVolume(SpatialCoordinateSystem headCoordinateSystem = null)
        {
            if (headCoordinateSystem == null)
            {
                var timestamp = PerceptionTimestampHelper.FromHistoricalTargetTime(DateTimeOffset.Now);
                headCoordinateSystem = _headFrame.GetStationaryCoordinateSystemAtTimestamp(timestamp);
            }

            if (headCoordinateSystem != null)
            {
                _surfaceObserver.SetBoundingVolume(
                    SpatialBoundingVolume.FromSphere(
                        headCoordinateSystem,
                        new SpatialBoundingSphere
                        {
                            Center = Vector3.Zero,
                            Radius = ObservationRadiusMeters
                        }));
            }
        }

        private static Vector3 ClosestPointOnTriangle(Vector3 point, Vector3 a, Vector3 b, Vector3 c)
        {
            var ab = b - a;
            var ac = c - a;
            if (Vector3.Cross(ab, ac).LengthSquared() < 1e-12f)
            {
                var abPoint = ClosestPointOnSegment(point, a, b);
                var bcPoint = ClosestPointOnSegment(point, b, c);
                var caPoint = ClosestPointOnSegment(point, c, a);
                var abDistance = Vector3.DistanceSquared(point, abPoint);
                var bcDistance = Vector3.DistanceSquared(point, bcPoint);
                var caDistance = Vector3.DistanceSquared(point, caPoint);
                return abDistance <= bcDistance && abDistance <= caDistance
                    ? abPoint
                    : bcDistance <= caDistance ? bcPoint : caPoint;
            }

            var ap = point - a;
            var d1 = Vector3.Dot(ab, ap);
            var d2 = Vector3.Dot(ac, ap);
            if (d1 <= 0 && d2 <= 0)
            {
                return a;
            }

            var bp = point - b;
            var d3 = Vector3.Dot(ab, bp);
            var d4 = Vector3.Dot(ac, bp);
            if (d3 >= 0 && d4 <= d3)
            {
                return b;
            }

            var vc = d1 * d4 - d3 * d2;
            if (vc <= 0 && d1 >= 0 && d3 <= 0)
            {
                return a + ab * (d1 / (d1 - d3));
            }

            var cp = point - c;
            var d5 = Vector3.Dot(ab, cp);
            var d6 = Vector3.Dot(ac, cp);
            if (d6 >= 0 && d5 <= d6)
            {
                return c;
            }

            var vb = d5 * d2 - d1 * d6;
            if (vb <= 0 && d2 >= 0 && d6 <= 0)
            {
                return a + ac * (d2 / (d2 - d6));
            }

            var va = d3 * d6 - d5 * d4;
            if (va <= 0 && d4 - d3 >= 0 && d5 - d6 >= 0)
            {
                var bc = c - b;
                return b + bc * ((d4 - d3) / ((d4 - d3) + (d5 - d6)));
            }

            var denominator = 1.0f / (va + vb + vc);
            var v = vb * denominator;
            var w = vc * denominator;
            return a + ab * v + ac * w;
        }

        private static Vector3 ClosestPointOnSegment(Vector3 point, Vector3 start, Vector3 end)
        {
            var segment = end - start;
            var lengthSquared = segment.LengthSquared();
            if (lengthSquared < 1e-12f)
            {
                return start;
            }

            var t = Math.Max(0, Math.Min(1, Vector3.Dot(point - start, segment) / lengthSquared));
            return start + segment * (float)t;
        }
    }
}
