using DataRepository;
using DataRepository.GateWay;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.StackExchangeRedis;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Caching.StackExchangeRedis; // Add this using directive
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OnlineExamSystem.Application;
using OnlineExamSystem.Models;
using ServicesClasseslibrary;
using ServicesClasseslibrary.WorkerServices.ExamEvaluation;
using StackExchange.Redis;
using System;

namespace OnlineExamSystem
{
    public class Startup
    {
        public Startup(IConfiguration configuration)
        {
            Configuration = configuration;
        }

        public IConfiguration Configuration { get; }

        // This method gets called by the runtime. Use this method to add services to the container.
        public void ConfigureServices(IServiceCollection services)
        {
            services.AddDbContext<DbConext>();
            services.AddDbContextFactory<DbConext>(options => { },ServiceLifetime.Scoped);





            
            

            services.AddSession(options =>
            {
                options.IdleTimeout = TimeSpan.FromMinutes(20);
                options.Cookie.HttpOnly = true;
                options.Cookie.IsEssential = true;
            });
            var redisHostName = Environment.GetEnvironmentVariable("Redis_HOSTNAME") ?? "localhost:6379";
            var redisOptions = ConfigurationOptions.Parse(redisHostName);
            redisOptions.AbortOnConnectFail = false;
            redisOptions.ConnectRetry = 10;
            redisOptions.ConnectTimeout = 5000;
            services.AddStackExchangeRedisCache(options =>
            {
                options.ConfigurationOptions = redisOptions;
                options.InstanceName = "ExamSystem:";
            });
            var redis = ConnectionMultiplexer.Connect(redisOptions);

            services.AddControllersWithViews(options =>
            {
                options.ModelBinderProviders.Insert(0, new OnlineExamSystem.Models.DtoModelBinderProvider());
                options.Filters.Add<GeneralAthorizationFilter>();
            });

            services.AddSession(options => {
                options.IdleTimeout = TimeSpan.FromMinutes(60);
                options.Cookie.HttpOnly = true;
                options.Cookie.IsEssential = true;
            });
            services.AddInfraStructure();
            services.AddBusinessLogicClasses();
            services.AddBackGroundServiceClasses();
           
        }

        // This method gets called by the runtime. Use this method to configure the HTTP request pipeline.
        public void Configure(IApplicationBuilder app, IWebHostEnvironment env)
        {
            if (env.IsDevelopment())
            {
                app.UseDeveloperExceptionPage();
                app.Use(async (ctx, next) =>
                    {
                        ctx.Response.Headers["X-Lab-Instance"] =
                            ctx.Connection.LocalPort == 5101 ? "A" : "B";
                        await next();
                    });
                
            }
            else
            {
                app.UseExceptionHandler("/Home/Error");
                // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
                app.UseHsts();
            }
            app.UseHttpsRedirection();
            app.UseStaticFiles();
            app.UseRouting();
            app.UseAuthorization();
            app.UseSession();
            app.UseEndpoints(endpoints =>
            {
                endpoints.MapControllerRoute(
                    name: "default",
                    pattern: "{controller=Home}/{action=Index}/{id?}");
                endpoints.MapHub<EvaluationHub>("/evaluationHub");
            });
          
            
        }
    }
}
