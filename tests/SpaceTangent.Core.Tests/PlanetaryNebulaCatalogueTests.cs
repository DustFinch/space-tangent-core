// SPDX-License-Identifier: GPL-2.0-or-later
using SpaceTangent.Contracts;
using SpaceTangent.Core.Observing;
using Xunit;

namespace SpaceTangent.Core.Tests;

public sealed class PlanetaryNebulaCatalogueTests
{
    [Theory]
    [InlineData("dso/m57", "NGC 6720", "PlanetaryRing", 2500)]
    [InlineData("dso/m27", "NGC 6853", "PlanetaryBipolar", 1240)]
    public void ReferenceNebulaeHaveStableAliasesAndFiniteSpatialCoordinates(string id, string alias, string morphology, double distance)
    {
        var body = Assert.IsType<DeepSkyObject>(DeepSkyIndex.Default.Find(new(id)));
        Assert.Equal(DeepSkyKind.Nebula, body.Kind);
        Assert.Equal(morphology, body.Morphology); Assert.Contains(alias, body.Aliases);
        Assert.InRange(body.RadiusLightYears, .5, 2);
        Assert.InRange(body.PositionKilometers.Length / StellarEntry.KilometersPerLightYear, distance - 1e-8, distance + 1e-8);
    }

    [Fact]
    public void LocalNebulaCoordinatesAndGeometryReplaceTheReferenceWithoutAnAlternativeId()
    {
        var directory = Directory.CreateTempSubdirectory("st-nebula-catalogue-");
        try
        {
            File.WriteAllText(Path.Combine(directory.FullName, "nebula.dsc"),
                "Nebula \"M 57:NGC 6720:Local Ring\" { RA 1 Dec 2 Distance 3000 Radius 2 Type \"PlanetaryRing\" Angle 25 Axis [0 1 0] }");
            var index = DeepSkyIndex.Load(directory.FullName);
            var body = Assert.IsType<DeepSkyObject>(index.Find(new("dso/m57")));
            Assert.Equal(15, body.RightAscensionDegrees); Assert.Equal(2, body.DeclinationDegrees);
            Assert.Equal(3000, body.DistanceLightYears); Assert.Equal(2, body.RadiusLightYears);
            Assert.NotEqual(Basis3d.Identity, body.Orientation);
            Assert.Single(index.Objects, item => item.Id == body.Id);
            Assert.Equal(DeepSkyIndex.Default.Find(new("dso/m27")), index.Find(new("dso/m27")));
        }
        finally { directory.Delete(true); }
    }
}
