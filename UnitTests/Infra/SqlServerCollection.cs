using UnitTests.Infra.Fixture;

namespace UnitTests.Infra;

[CollectionDefinition("SqlServer")]
public sealed class SqlServerCollection
    : ICollectionFixture<SqlServerFixture>
{
}
