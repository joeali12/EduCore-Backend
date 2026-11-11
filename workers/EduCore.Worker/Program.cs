using EduCore.Infrastructure;
using EduCore.Infrastructure.Configuration;
using EduCore.Worker;

var builder = Host.CreateApplicationBuilder(args);
ProductionSecurityConfiguration.ValidateDatabaseForEnvironment(builder.Configuration, builder.Environment);
builder.Services.AddEduCoreInfrastructure(builder.Configuration);
builder.Services.AddHostedService<Worker>();

var host = builder.Build();
host.Run();
