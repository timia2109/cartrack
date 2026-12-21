# Third-party notices

CarTrack is distributed under the MIT license. The following components retain their own licenses and copyright notices.

## Frontend

The Bun production build copies the license files of the frontend dependencies, including the CSS libraries Tailwind CSS and daisyUI, and writes a versioned manifest to `wwwroot/licenses/npm/manifest.json`. These files accompany the compiled frontend in the CarTrack image and are served at `/licenses/npm/manifest.json`. The Inter font is licensed under the SIL Open Font License 1.1 and its notice is also available at `/licenses/inter.txt`. The packages use primarily MIT, ISC, BSD-3-Clause and OFL-1.1 licenses. The manifest contains the resolved package-specific licenses and paths to the actual notice texts.

## .NET packages

The image includes notices and NuGet metadata from the restored packages in `/app/licenses/nuget/`. The locked package metadata identifies versions, license expressions, and source repositories. The separate texts below cover packages whose NuGet archives declare a license expression but do not contain the corresponding full license file.

| Packages | License | Source and accompanying text |
|---|---|---|
| Microsoft.AspNetCore.OpenApi 10.0.15 | MIT | [.NET source](https://github.com/dotnet/dotnet/tree/8e0f8ed2312954727f8919d7d1c2f78b483b4ee7), [license](licenses/backend/dotnet-foundation.txt) |
| Microsoft.OpenApi 2.13.0 | MIT | [OpenAPI.NET source](https://github.com/microsoft/OpenAPI.NET/tree/0b8c9d697dcf0fca2d107cb79517c56d3f9ae940), [license](licenses/backend/openapi-dotnet.txt) |
| Scalar.AspNetCore 3.0.1 | MIT | [Scalar source](https://github.com/scalar/scalar/tree/9279177f0e34ffb57168161e94a66a32565d3ae5), [license](licenses/backend/scalar.txt) |
| .NET and ASP.NET Core 10.0.16 packages, Entity Framework Core 10.0.16, Microsoft.Bcl.Cryptography, Microsoft.Extensions.DependencyModel | MIT | [.NET source](https://github.com/dotnet/dotnet/tree/70751fcf866e05a69b085a8d9e233b5da81aef80), [license](licenses/backend/dotnet-foundation.txt) |
| Microsoft.CodeAnalysis 5.0.0 family | MIT | [Roslyn source](https://github.com/dotnet/roslyn/tree/6c4a46a31302167b425d5e0a31ea83c9a9aa1d09), identical [.NET Foundation license](licenses/backend/dotnet-foundation.txt) |
| System.Diagnostics.DiagnosticSource 11.0.0 | MIT | [.NET source](https://github.com/dotnet/dotnet/tree/297acf930fb0f5c07fd4e51d78e521b4ad2e5d1f), identical [.NET Foundation license](licenses/backend/dotnet-foundation.txt) |
| Microsoft.Build.Framework 18.0.2 | MIT | [MSBuild source](https://github.com/dotnet/msbuild/tree/995a3dce41788caebf2b8ca6602a7431f08bfd06), [license](licenses/backend/msbuild.txt) |
| Microsoft.IdentityModel and System.IdentityModel.Tokens.Jwt 8.19.2 | MIT | [IdentityModel release source](https://github.com/AzureAD/azure-activedirectory-identitymodel-extensions-for-dotnet/tree/8.19.2), [license](licenses/backend/identitymodel.txt) |
| Microsoft.VisualStudio.SolutionPersistence 1.0.52 | MIT | [source](https://github.com/microsoft/vs-solutionpersistence/tree/19c3ca7dc997dba2b3a86f6c666e9f717f34c8fe), [license](licenses/backend/solutionpersistence.txt) |
| Humanizer.Core 2.14.1 | MIT | [source](https://github.com/Humanizr/Humanizer/tree/3ebc38de585fc641a04b0e78ed69468453b0f8a1), [license](licenses/backend/humanizer.txt) |
| Mono.TextTemplating 3.0.0 | MIT | [source](https://github.com/mono/t4/tree/cb559e2032efd50b926c12927430c82b44d29b1d), [license](licenses/backend/mono-texttemplating.txt) |
| Npgsql 10.0.4 | PostgreSQL License | [source](https://github.com/npgsql/npgsql/tree/a445c040bf90b22e8921c4a079549c6ce154c9e3), [license](licenses/backend/npgsql.txt) |
| Npgsql.EntityFrameworkCore.PostgreSQL 10.0.4 | PostgreSQL License | [source](https://github.com/npgsql/efcore.pg/tree/fe1109ecf52646ed6fc718a9a233353ef2e7baf9), [license](licenses/backend/npgsql-efcore.txt) |
| OpenTelemetry SDK and OTLP exporter 1.22.0 | Apache-2.0 | [source](https://github.com/open-telemetry/opentelemetry-dotnet/tree/2563321301c8ddaed308a00add77ecfaaa341bf5), bundled LICENSE and THIRD-PARTY-NOTICES |
| Newtonsoft.Json 13.0.4, System.CodeDom and System.Composition | MIT | License and notices from the restored package archives |

## Linux runtime and native image processors

The ASP.NET Core Ubuntu runtime base image retains its own [license and source information](https://github.com/dotnet/dotnet-docker). Ubuntu package copyright and individual license notices are preserved under `/usr/share/doc/<package>/copyright`. Each image contains `/app/licenses/ubuntu-packages.tsv` recording the installed binary package, version, source package and source version for that architecture.

The verified build includes libvips-tools and libvips42t64 from Ubuntu source package `vips` 8.15.1-1.1build4 (LGPL-2.1), libheif1 and libheif-plugin-libde265 from `libheif` 1.17.6-1ubuntu4.11 (LGPL-3+ and additional component licenses), and libde265-0 from `libde265` 1.0.15-1ubuntu0.2 (LGPL-3+ and additional component licenses). These dynamic system libraries are used by short-lived native image-processing programs. Ubuntu source package information and corresponding versions can be located in the [Ubuntu source archive](https://archive.ubuntu.com/ubuntu/pool/) and on [Launchpad](https://launchpad.net/ubuntu).

The actual runtime package inventory, notices, and corresponding source availability must be checked for each distributed image architecture. If the Ubuntu archive no longer provides an applicable source version, corresponding sources may also be found in the [Ubuntu snapshot archive](https://snapshot.ubuntu.com/). For example, the older Perl source version `5.38.2-3.2ubuntu0.8` from the AMD64 acceptance build and its source archives are available in the [19 December 2026 snapshot](https://snapshot.ubuntu.com/ubuntu/20261219T000000Z/pool/main/p/perl/perl_5.38.2-3.2ubuntu0.8.dsc). If the corresponding source cannot be obtained from these archives, obtain and retain it or make it available in accordance with its redistribution terms before publication.

## Vehicle catalog and model images

MeterApp Vehicle DB is attributed in the [README](README.md#license-and-attribution) and the application. Its CC BY 4.0 compilation and the original source conditions are documented in the applied release. Each accepted Wikimedia image retains its own author, license, source link and modification information in the application. The CarTrack source license does not replace these separate licenses.
