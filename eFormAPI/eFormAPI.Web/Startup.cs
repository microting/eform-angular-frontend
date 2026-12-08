/*
The MIT License (MIT)

Copyright (c) 2007 - 2021 Microting A/S

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
*/

using eFormAPI.Web.Infrastructure.Models;
using HealthChecks.UI.Client;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microting.eForm.Infrastructure.Factories;

namespace eFormAPI.Web;

using Services.Import;
using System;
using Microting.eFormApi.BasePn.Infrastructure.Helpers;
using System.Linq;
using System.Collections.Generic;
using Abstractions;
using Abstractions.Advanced;
using Abstractions.Eforms;
using Abstractions.Security;
using Hosting;
using Hosting.Extensions;
using Hosting.Security;
using Hosting.SentryIntegration;
using Microsoft.AspNetCore.Routing;
using Infrastructure.Models.Settings.Plugins;
using Infrastructure.Models.DelegatedAccess;
using Infrastructure.Models.CentralLogin;
using Services.CentralLogin;
using Hosting.CentralLogin;
using Services;
using Services.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Localization;
using Microting.eFormApi.BasePn.Abstractions;
using Microting.eFormApi.BasePn.Abstractions.Translation;
using Microting.eFormApi.BasePn.Infrastructure.Database.Entities;
using Microting.eFormApi.BasePn.Infrastructure.Models.Application;
using Microting.eFormApi.BasePn.Localization;
using Microting.eFormApi.BasePn.Localization.Abstractions;
using Microting.eFormApi.BasePn.Services;
using Services.Export;
using Services.Mailing.CasePost;
using Services.Mailing.EmailRecipients;
using Services.Mailing.EmailService;
using Services.Mailing.EmailTags;
using Microsoft.Extensions.Hosting;
using Microsoft.OpenApi;
using System.IO;
using Microsoft.Extensions.PlatformAbstractions;
using Microting.EformAngularFrontendBase.Infrastructure.Data;
using Microting.EformAngularFrontendBase.Infrastructure.Data.Factories;
using Services.Eform;
using RabbitMQ.Client;


public class Startup(IConfiguration configuration)
{
    private bool _sdkPresent;

    // ReSharper disable once MemberCanBePrivate.Global
    public IConfiguration Configuration { get; } = configuration;

    // This method gets called by the runtime. Use this method to add services to the container.
    public void ConfigureServices(IServiceCollection services)
    {
        Log.LogEvent("Startup.ConfigureServices");
        // TODO check if we need this or code needs to be updated.
        services.AddMvc(options =>
        {
            options.EnableEndpointRouting = false;
            options.MaxModelBindingCollectionSize = int.MaxValue;
        });

        // Configuration
        services.AddOptions();
        services.AddLogging(loggingBuilder =>
        {
            // loggingBuilder.AddConfiguration(Configuration.GetSection("Logging"));
            loggingBuilder.AddConsole();
            loggingBuilder.AddDebug();
        });
        // Tenant → my.microting.com user sync (central login); a singleton, read by every pooled BaseDbContext.
        services.AddSingleton<CentralUserSyncInterceptor>();
        if (!string.IsNullOrEmpty(Configuration["ConnectionString"]))
        {
            Log.LogEvent("We do have a ConnectionString");
            services.AddEntityFrameworkMySql()
                .AddDbContextPool<BaseDbContext>((sp, o) => o.UseMySql(
                    Configuration["ConnectionString"], new MariaDbServerVersion(
                        ServerVersion.AutoDetect(Configuration["ConnectinString"])), mySqlOptionsAction: builder =>
                    {
                        builder.EnableRetryOnFailure();
                        builder.UseParameterizedCollectionMode(ParameterTranslationMode.Constant);
                    }).WithCentralSync(sp));

            services.AddHealthChecks()
                .AddMySql(Configuration["ConnectinString"]!);
            try {
                var dbContextFactory = new MicrotingDbContextFactory();
                var dbcontext =
                    dbContextFactory.CreateDbContext([Configuration["ConnectinString"].Replace("Angular", "SDK")]);

                var rabbithost = dbcontext.Settings.First(x => x.Name == "rabbitMqHost").Value;
                var rabbituser = dbcontext.Settings.First(x => x.Name == "rabbitMqUser").Value;
                var rabbitpass = dbcontext.Settings.First(x => x.Name == "rabbitMqPassword").Value;

                services
                    .AddSingleton(sp =>
                    {
                        var factory = new ConnectionFactory
                        {
                            HostName = rabbithost,
                            UserName = rabbituser,
                            Password = rabbitpass,
                            AutomaticRecoveryEnabled = true, // helps in case of brief network issues
                            RequestedConnectionTimeout = TimeSpan.FromSeconds(10)
                        };
                        return factory.CreateConnectionAsync().GetAwaiter().GetResult();
                    })
                    .AddHealthChecks()
                    .AddRabbitMQ();

                _sdkPresent = true;
            }
            catch (Exception ex) {
                Log.LogException(ex.Message);
                _sdkPresent = false;
            }
        }
        else
        {
            Log.LogEvent($"We don't have a ConnectionString");
            if (!string.IsNullOrEmpty(Configuration.MyConnectionString()))
            {
                Log.LogEvent($"We don't have a ConnectionString, so using default");
                if (Configuration.MyConnectionString() != "...")
                {
                    Log.LogEvent("Using the DefaultConnection ConnectionString");
                    services.AddEntityFrameworkMySql()
                        .AddDbContextPool<BaseDbContext>((sp, o) => o.UseMySql(
                            Configuration.MyConnectionString(), new MariaDbServerVersion(
                                ServerVersion.AutoDetect(Configuration.MyConnectionString())), mySqlOptionsAction: builder =>
                            {
                                builder.EnableRetryOnFailure();
                                builder.UseParameterizedCollectionMode(ParameterTranslationMode.Constant);
                            }).WithCentralSync(sp));

                    services.AddHealthChecks()
                        .AddMySql(Configuration.MyConnectionString());
                    try {
                        var dbContextFactory = new MicrotingDbContextFactory();
                        var dbcontext =
                            dbContextFactory.CreateDbContext([Configuration.MyConnectionString().Replace("Angular", "SDK")
                            ]);
                        var rabbithost = dbcontext.Settings.First(x => x.Name == "rabbitMqHost").Value;
                        var rabbituser = dbcontext.Settings.First(x => x.Name == "rabbitMqUser").Value;
                        var rabbitpass = dbcontext.Settings.First(x => x.Name == "rabbitMqPassword").Value;

                        services
                            .AddSingleton(sp =>
                            {
                                var factory = new ConnectionFactory
                                {
                                    HostName = rabbithost,
                                    UserName = rabbituser,
                                    Password = rabbitpass,
                                    AutomaticRecoveryEnabled = true, // helps in case of brief network issues
                                    RequestedConnectionTimeout = TimeSpan.FromSeconds(10)
                                };
                                return factory.CreateConnectionAsync().GetAwaiter().GetResult();
                            })
                            .AddHealthChecks()
                            .AddRabbitMQ();


                        _sdkPresent = true;
                    }
                    catch (Exception ex) {
                        Log.LogException(ex.Message);
                        _sdkPresent = false;
                    }
                }
                else
                {
                    Log.LogEvent("Setting default as active connection string.");
                    // We use this hack to get the project started and we actually don't use this connection, but it's needed for the service to start.
                    // Once we have the correct connectionstring in the connection.json, we restart the server and the above method is used.
                    services.AddEntityFrameworkMySql()
                        .AddDbContextPool<BaseDbContext>((sp, o) => o.UseMySql(
                            "server=localhost;", new MariaDbServerVersion(
                                new Version(10, 4, 0)), mySqlOptionsAction: builder =>
                            {
                                builder.EnableRetryOnFailure();
                            }).WithCentralSync(sp));
                }
            }
        }

        // plugins
        services.AddEFormPluginsDbContext(Configuration, Program.EnabledPlugins);
        // Identity services
        services.AddIdentity<EformUser, EformRole>()
            .AddEntityFrameworkStores<BaseDbContext>()
            .AddDefaultTokenProviders()
            .AddSignInManager<CentralAwareSignInManager>();
        // Authentication
        services.AddEFormAuth(Configuration, GetPluginsPermissions());
        // Login brute-force brake (failed password checks per client: REST login, google-auth-key, gRPC login)
        LoginRateLimit.Register(services, Configuration);
        // Localization
        services.AddTransient<IEformLocalizerFactory, JsonStringLocalizerFactory>();
        services.AddTransient<IStringLocalizerFactory, ResourceManagerStringLocalizerFactory>();
        services.AddTransient<IStringLocalizer, JsonStringLocalizer>();
        services.AddLocalization(options => options.ResourcesPath = "Resources");
        // MVC and API services with Plugins
        services.AddEFormMvc(Program.EnabledPlugins);
        // Writable options
        services.ConfigureWritable<ConnectionStrings>(Configuration.GetSection("ConnectionStrings"),
            "connection.json");
        // Database options
        services.ConfigureDbOptions<ApplicationSettings>(Configuration.GetSection("ApplicationSettings"));
        services.ConfigureDbOptions<EmailSettings>(Configuration.GetSection("EmailSettings"));
        services.ConfigureDbOptions<LoginPageSettings>(Configuration.GetSection("LoginPageSettings"));
        services.ConfigureDbOptions<HeaderSettings>(Configuration.GetSection("HeaderSettings"));
        services.ConfigureDbOptions<eFormAPI.Web.Infrastructure.Models.Settings.Admin.AppearanceSettings>(
            Configuration.GetSection("AppearanceSettings"));
        var configurationSection = Configuration.GetSection("ConnectionStringsSdk");
        if (Configuration.MyConnectionString().Contains("127.0.0.1"))
        {
            configurationSection.GetSection("SdkConnection").Value = configurationSection.GetSection("SdkConnection")!.Value.Replace(
                "mariadb-cluster-mariadb-galera",
                "127.0.0.1");
        }
        services.ConfigureDbOptions<ConnectionStringsSdk>(configurationSection);
        services.ConfigureDbOptions<EformTokenOptions>(Configuration.GetSection("EformTokenOptions"));
        services.ConfigureDbOptions<DelegatedAccessOptions>(Configuration.GetSection("DelegatedAccess"));
        services.ConfigureDbOptions<IdentityModeOptions>(Configuration.GetSection("Identity"));
        services.AddScoped<ISiteAddressProvider, SiteAddressProvider>();
        services.AddHttpClient<ICentralIdentityClient, CentralIdentityClient>(c => c.Timeout = TimeSpan.FromSeconds(3));
        // Re-pushes every linked user at start-up and every 6 h in Shadow/Central; does nothing in Local.
        services.AddHostedService<CentralReconcileService>();
        services.ConfigureDbOptions<PluginStoreSettings>(Configuration.GetSection("PluginStoreSettings"));
        // Database plugins options
        foreach (var plugin in Program.EnabledPlugins)
        {
            plugin.ConfigureOptionsServices(
                services,
                Configuration
            );
        }

        // Use HttpClient factory
        services.AddHttpClient();
        // Form options
        services.Configure<FormOptions>(x =>
        {
            x.ValueLengthLimit = int.MaxValue;
            x.ValueCountLimit = int.MaxValue;
            x.MultipartBodyLengthLimit = long.MaxValue; // In case of multipart
        });
        // Register the Swagger generator, defining one or more Swagger documents
        services.AddSwaggerGen(c =>
        {
            c.SwaggerDoc("v1", new OpenApiInfo
            {
                Version = "v1",
                Title = "eForm API",
                Description = "API documentation"
            });
            //Set the comments path for the swagger json and ui.
            var basePath = PlatformServices.Default.Application.ApplicationBasePath;
            var xmlPath = Path.Combine(basePath, "API.doc.xml");
            c.IncludeXmlComments(xmlPath);
            // UseFullTypeNameInSchemaIds replacement for .NET Core
            c.CustomSchemaIds(x => x.FullName);
            c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Description =
                    "JWT Authorization header using the Bearer scheme. \r\n" +
                    "\r\n Enter 'Bearer' [space] and then your token in the text input below.\r\n" +
                    "\r\nExample: \"Bearer 12345abcdef\"",
                Name = "Authorization",
                In = ParameterLocation.Header,
                Type = SecuritySchemeType.ApiKey,
                Scheme = "Bearer"
            });

            c.AddSecurityRequirement(document => new OpenApiSecurityRequirement()
            {
                [new OpenApiSecuritySchemeReference("Bearer", document)] = new List<string>()
            });
        });
        try
        {
            Console.WriteLine("info: Startup.ConfigureServices: GoogleTranslate");
            var apiKey = Environment.GetEnvironmentVariable("API_KEY");
            Console.WriteLine("info: Startup.ConfigureServices: GoogleTranslate: API key configured: " + !string.IsNullOrEmpty(apiKey));
            services.Configure(new Action<GoogleTranslateOptions>(options =>
            {
                options.ApiKey = apiKey;
            }));
        }
        catch (Exception ex)
        {
            Console.WriteLine("info: Startup.ConfigureServices: GoogleTranslate failed with:" + ex.Message);
            Log.LogException(ex.Message);
        }
        ConnectServices(services);

        // gRPC
        services.AddGrpc();

        // Each plugin's AddGrpc() call registers a duplicate "Unimplemented service"
        // fallback endpoint. Multiple duplicates cause AmbiguousMatchException on any
        // unmapped gRPC route. This policy keeps a single fallback at routing time.
        services.AddSingleton<MatcherPolicy, DeduplicateUnimplementedGrpcMatcherPolicy>();

        // plugins
        services.AddEFormPlugins(Program.EnabledPlugins);
    }

    // This method gets called by the runtime. Use this method to configure the HTTP request pipeline.
    public void Configure(IApplicationBuilder app, IWebHostEnvironment env)
    {
        // First: the login brake keys on the TCP peer and X-Forwarded-For as they arrived, before
        // UseForwardedHeaders (Development) rewrites them.
        app.Use(LoginRateLimit.CaptureOriginalConnection);
        if (env.IsDevelopment())
        {
            app.UseForwardedHeaders(new ForwardedHeadersOptions
            {
                ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
                // IIS is also tagging a X-Forwarded-For header on, so we need to increase this limit,
                // otherwise the X-Forwarded-For we are passing along from the browser will be ignored
                ForwardLimit = 2
            });
        }

        if (env.IsDevelopment())
        {
            app.UseDeveloperExceptionPage();
        }
        else
        {
            app.UseHsts();
        }

        app.UseHttpsRedirection();
        if (env.IsDevelopment())
        {
            //loggerFactory.AddConsole(Configuration.GetSection("Logging"));
            //loggerFactory.AddDebug();
        }

        app.UseDefaultFiles();
        app.UseStaticFiles();
        app.UseAuthentication();
        // Resolved here so its configuration warnings are logged at startup, not at the first login.
        app.ApplicationServices.GetRequiredService<LoginRateLimit>();
        app.UseMiddleware<LoginRateLimit>();
        app.UseSentryHost();
        // Plugins
        app.UseEFormLocalization();
        // MVC
        app.UseMvc(routes =>
        {
            routes.MapRoute(
                "default",
                "api/{controller=Home}/{action=Index}/{id?}");
        });

        if (env.IsDevelopment())
        {
            // Since swagger is not accessible from outside the local server we do not need to disable it for production.
            app.UseSwagger();
            app.UseSwaggerUI(c => { c.SwaggerEndpoint("/swagger/v1/swagger.json", "API V1"); });
        }
        if (_sdkPresent)
        {
            app.UseHealthChecks("/healtz", new HealthCheckOptions
            {
                ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponse
            });
        }

        // gRPC + Plugins
        app.UseRouting();
        app.UseEFormPlugins(Program.EnabledPlugins);
        app.UseEndpoints(endpoints =>
        {
            endpoints.MapGrpcService<Services.GrpcServices.EformAuthGrpcService>();
        });

        // Route all unknown requests to app root
        app.UseAngularMiddleware(env);
        FixUserToWorkerLinks();
    }


    private static void ConnectServices(IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddSingleton<ILocalizationService, LocalizationService>();
        services.AddSingleton<IEFormCoreService, EFormCoreService>();
        services.AddScoped<ITagsService, TagsService>();
        services.AddScoped<ITemplateColumnsService, EFormColumnsService>();
        services.AddScoped<IUnitsService, UnitsService>();
        services.AddScoped<IWorkersService, WorkersService>();
        services.AddScoped<ISitesService, SitesService>();
        services.AddScoped<IFoldersService, FoldersService>();
        services.AddScoped<IDeviceUsersService, DeviceUsersService>();
        services.AddTransient<IEmailSender, EmailSender>();
        services.AddTransient<IEmailService, EmailService>();
        services.AddScoped<IEntitySearchService, EntitySearchService>();
        services.AddScoped<IEntitySelectService, EntitySelectService>();
        services.AddScoped<ICasesService, CasesService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IAccountService, AccountService>();
        services.AddScoped<IExternalUserLinkService, ExternalUserLinkService>();
        services.AddScoped<IWorkerAccountLookup, WorkerAccountLookup>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IDelegatedAssertionValidator, DelegatedAssertionValidator>();
        services.AddScoped<IDelegatedSignInService, DelegatedSignInService>();
        services.AddScoped<ICentralSignInService, CentralSignInService>();
        services.AddScoped<ICentralMirrorService, CentralMirrorService>();
        services.AddScoped<IPhoneOnlyWorkerSync, PhoneOnlyWorkerSync>();
        services.AddScoped<IContactVerificationService, ContactVerificationService>();
        services.AddScoped<IAdminService, AdminService>();
        services.AddScoped<ISettingsService, SettingsService>();
        services.AddScoped<ITemplatesService, EFormService>();
        services.AddScoped<ISecurityGroupService, SecurityGroupService>();
        services.AddTransient<IClaimsService, ClaimsService>();
        services.AddScoped<IPermissionsService, PermissionsService>();
        services.AddScoped<IMenuService, MenuService>();
        services.AddScoped<IEformGroupService, EformGroupService>();
        services.AddScoped<IEformPermissionsService, EformPermissionsService>();
        services.AddScoped<IEformReportsService, EformReportsService>();
        services.AddScoped<IPluginsManagementService, PluginsManagementService>();
        services.AddScoped<IEmailTagsService, EmailTagsService>();
        services.AddScoped<IEmailRecipientsService, EmailRecipientsService>();
        services.AddScoped<ICasePostService, CasePostService>();
        services.AddScoped<ICasePostBaseService, CasePostService>();
        services.AddTransient<IEformExcelExportService, EformExcelExportService>();
        services.AddTransient<IEformExcelImportService, EformExcelImportService>();
        services.AddScoped<IEformCaseReportService, EformCaseReportService>();
        services.AddScoped<IWordService, WordService>();
        services.AddScoped<ITemplateVisualEditorService, EFormVisualEditorService>();
        services.AddSingleton<ITranslationService, TranslationService>();
        services.AddScoped<ICmsService, CmsService>();
    }

    private ICollection<PluginPermissionModel> GetPluginsPermissions()
    {

        var permissions = new List<PluginPermissionModel>();
        if (Configuration.MyConnectionString() != "...")
        {
            var contextFactory = new BaseDbContextFactory();
            using var dbContext = contextFactory.CreateDbContext([Configuration.MyConnectionString()]);
            foreach (var eformPlugin in dbContext.EformPlugins
                         .AsNoTracking()
                         .Where(x => x.ConnectionString != "..."))
            {
                var plugin = Program.EnabledPlugins.FirstOrDefault(p => p.PluginId == eformPlugin.PluginId);
                if (plugin == null) continue;
                if (Configuration.MyConnectionString().Contains("127.0.0.1"))
                {
                    eformPlugin.ConnectionString = eformPlugin.ConnectionString.Replace(
                        "mariadb-cluster-mariadb-galera",
                        "127.0.0.1");
                }
                var permissionsManager = plugin.GetPermissionsManager(eformPlugin.ConnectionString);
                if(permissionsManager != null)
                {
                    permissions.AddRange(permissionsManager.GetPluginPermissions().Result);
                }
            }
        }

        return permissions;
    }

    // TODO remove, when we are sure that all users have been fixed.
    // This method is only needed for a short period of time to fix the users that already exist.
    // It matches users to workers based on First and Last name, and updates the email on the worker.
    // It is not a perfect solution, but it is the best we can do without having a direct link between the two.
    // It is assumed that users have unique First and Last names.
    // If there are multiple workers with the same name, only the first one found will be updated.
    /// <summary>
    /// The users <see cref="FixUserToWorkerLinks"/> copies an e-mail from. A phone-only user (#8274) is
    /// skipped: its worker is linked by phone and stores the synthetic address written by BackendConfiguration
    /// and PhoneOnlyWorkerSync, so a name match must not guess it onto another worker.
    /// </summary>
    public static IEnumerable<EformUser> UsersToLinkToWorkers(IEnumerable<EformUser> users)
        => users.Where(u => !PhoneOnlyLogin.IsSynthetic(u.Email));

    // If a worker already has an email, it will be overwritten.
    // After a while this method should be removed again.
    private void FixUserToWorkerLinks()
    {
        if (Configuration.MyConnectionString() == "...") return;
        var contextFactory = new BaseDbContextFactory();
        using var dbContext = contextFactory.CreateDbContext([Configuration.MyConnectionString()]);

        var sdkDbContextFactory = new MicrotingDbContextFactory();
        using var sdkDbContext =
            sdkDbContextFactory.CreateDbContext([Configuration.MyConnectionString().Replace("Angular", "SDK")]);

        var users = UsersToLinkToWorkers(dbContext.Users.AsNoTracking().ToList());
        foreach (var user in users)
        {
            var fullName = (user.FirstName + user.LastName).Trim().ToLower().Replace(" ", "");
            try
            {
                var worker = sdkDbContext.Workers.FirstOrDefault(x =>
                    (x.FirstName + x.LastName).Trim().ToLower().Replace(" ", "") == fullName &&
                    x.WorkflowState != "removed");
                if (worker == null) continue;
                worker.Email = user.Email;
                worker.Update(sdkDbContext).GetAwaiter().GetResult();
            } catch (Exception ex)
            {
                Log.LogException($"Error updating worker for user {user.Id}: {ex.Message}");
            }
        }
    }
}