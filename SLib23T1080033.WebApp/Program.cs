using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;
using SLib23T1080033.BusinessLayer;
using SLib23T1080033.DataLayer.Interfaces;
using SLib23T1080033.DataLayer.SQLServer;
using SLib23T1080033.WebApp.Application;

var builder = WebApplication.CreateBuilder(args);

// Đăng ký MVC
builder.Services.AddControllersWithViews(options =>
{
    options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
});

// Cấu hình xác thực bằng Cookie
builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.Cookie.Name = "SLib23T1080033.Auth";

        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
    });

// Đăng ký phân quyền
builder.Services.AddAuthorization();

// Đăng ký dịch vụ lưu trữ tệp ngoài thư mục project (SLibStorage)
builder.Services.Configure<FileStorageOptions>(
    builder.Configuration.GetSection(FileStorageOptions.SectionName));
builder.Services.AddSingleton<IFileStorageService, ExternalDiskFileStorageService>();

// Đăng ký DbHelper
builder.Services.AddScoped<DbHelper>();
builder.Services.AddScoped<IAccountRepository, AccountRepository>();
builder.Services.AddScoped<BootstrapAdministratorProvisioner>();

// Đăng ký AuthorRepository và AuthorService
builder.Services.AddScoped<IAuthorRepository, AuthorRepository>();
builder.Services.AddScoped<AuthorService>();

// Đăng ký PublisherRepository và PublisherService
builder.Services.AddScoped<IPublisherRepository, PublisherRepository>();
builder.Services.AddScoped<PublisherService>();

// Đăng ký LanguageRepository và LanguageService
builder.Services.AddScoped<ILanguageRepository, LanguageRepository>();
builder.Services.AddScoped<LanguageService>();

// Đăng ký CategoryRepository và CategoryService
builder.Services.AddScoped<ICategoryRepository, CategoryRepository>();
builder.Services.AddScoped<CategoryService>();

// Đăng ký LocationRepository và LocationService
builder.Services.AddScoped<ILocationRepository, LocationRepository>();
builder.Services.AddScoped<LocationService>();

// Đăng ký MemberTypeRepository và MemberTypeService
builder.Services.AddScoped<IMemberTypeRepository, MemberTypeRepository>();
builder.Services.AddScoped<MemberTypeService>();

// Đăng ký MemberRepository và MemberService
builder.Services.AddScoped<IMemberRepository, MemberRepository>();
builder.Services.AddScoped<MemberService>();

// Đăng ký EmployeeRepository và EmployeeService
builder.Services.AddScoped<IEmployeeRepository, EmployeeRepository>();
builder.Services.AddScoped<EmployeeService>();

// Đăng ký BookRepository, BookService, BookCopyRepository và BookCopyService
builder.Services.AddScoped<IBookRepository, BookRepository>();
builder.Services.AddScoped<BookService>();
builder.Services.AddScoped<IBookCopyRepository, BookCopyRepository>();
builder.Services.AddScoped<BookCopyService>();

// Đăng ký LoanRepository và LoanService (Nghiệp vụ Mượn & Trả sách)
builder.Services.AddScoped<ILoanRepository, LoanRepository>();
builder.Services.AddScoped<LoanService>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    await scope.ServiceProvider
        .GetRequiredService<BootstrapAdministratorProvisioner>()
        .ProvisionAsync();

    await scope.ServiceProvider
        .GetRequiredService<LoanService>()
        .EnsureLoanRequestSchemaAsync();
}

// Cấu hình HTTP request pipeline
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

// Phục vụ ảnh upload từ thư mục lưu trữ bên ngoài project
var fileStorageOptions = builder.Configuration
    .GetSection(FileStorageOptions.SectionName)
    .Get<FileStorageOptions>() ?? new FileStorageOptions();

var externalStorageRoot = fileStorageOptions.ResolveRootPath(app.Environment.ContentRootPath);
Directory.CreateDirectory(externalStorageRoot);
Directory.CreateDirectory(Path.Combine(
    externalStorageRoot,
    FileStorageOptions.NormalizeSubFolder(fileStorageOptions.BookCoversFolder, "books")));
Directory.CreateDirectory(Path.Combine(
    externalStorageRoot,
    FileStorageOptions.NormalizeSubFolder(fileStorageOptions.AvatarsFolder, "avatar")));

var allowedImageContentTypes = new FileExtensionContentTypeProvider(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
{
    [".jpg"] = "image/jpeg",
    [".jpeg"] = "image/jpeg",
    [".jfif"] = "image/jpeg",
    [".png"] = "image/png",
    [".webp"] = "image/webp",
    [".gif"] = "image/gif"
});

app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(externalStorageRoot),
    RequestPath = fileStorageOptions.NormalizedRequestPath,
    ContentTypeProvider = allowedImageContentTypes,
    ServeUnknownFileTypes = false,
    OnPrepareResponse = ctx =>
    {
        ctx.Context.Response.Headers["X-Content-Type-Options"] = "nosniff";
        ctx.Context.Response.Headers["Cache-Control"] = "public,max-age=604800";
    }
});

app.UseRouting();

// Xác thực người dùng trước khi kiểm tra quyền
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();