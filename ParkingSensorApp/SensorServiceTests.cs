using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using Windows.Perception.Spatial;
using Windows.Perception.Spatial.Surfaces;

namespace ParkingSensorApp.Tests
{
    [TestClass]
    public class SensorServiceTests
    {
        [TestMethod]
        public void TestCalculateDistanceToMesh()
        {
            // Arrange
            var sensorService = new SensorService();
            var mockSurfaceInfo = new SpatialSurfaceInfo
            {
                Id = Guid.NewGuid(),
                UpdateTime = DateTimeOffset.Now,
                TryComputeLatestMesh = (out SpatialSurfaceMeshBuffer meshBuffer, out SpatialSurfaceMeshOptions meshOptions)
                    =>
                    {
                        meshBuffer = new SpatialSurfaceMeshBuffer();
                        meshOptions = SpatialSurfaceMeshOptions.VertexPositions;
                        return true;
                    }
            };

            // Act
            var distance = sensorService.CalculateDistanceToMesh(mockSurfaceInfo);

            // Assert
            Assert.IsTrue(distance > 0, "Distance should be positive");
        }

        [TestMethod]
        public void TestObstacleDetection()
        {
            // Arrange
            var sensorService = new SensorService();
            var mockSurfaceInfo = new SpatialSurfaceInfo
            {
                Id = Guid.NewGuid(),
                UpdateTime = DateTimeOffset.Now,
                TryComputeLatestMesh = (out SpatialSurfaceMeshBuffer meshBuffer, out SpatialSurfaceMeshOptions meshOptions)
                    =>
                    {
                        meshBuffer = new SpatialSurfaceMeshBuffer();
                        meshOptions = SpatialSurfaceMeshOptions.VertexPositions;
                        return true;
                    }
            };

            // Act
            var isObstacle = sensorService.IsObstacleDetected(mockSurfaceInfo);

            // Assert
            Assert.IsFalse(isObstacle, "No obstacle should be detected with default mock data");
        }
    }
}