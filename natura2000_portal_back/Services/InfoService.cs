using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using natura2000_portal_back.Data;
using natura2000_portal_back.Models;
using natura2000_portal_back.Models.release_db;
using natura2000_portal_back.Models.ViewModel;

namespace natura2000_portal_back.Services
{
    public class InfoService : IInfoService
    {
        private readonly N2KBackboneContext _dataContext;
        private readonly N2KReleasesLegacyContext _releaseLegacyContext;
        private readonly N2KReleasesContext _releaseContext;

        public InfoService(N2KBackboneContext dataContext, N2KReleasesContext releaseContext, N2KReleasesLegacyContext releaseLegacyContext)
        {
            _dataContext = dataContext;
            _releaseContext = releaseContext;
            _releaseLegacyContext = releaseLegacyContext;
        }

        public async Task<List<ReleasesCatalog>> GetOfficialReleases(Boolean initialValidation, Boolean internalViewers, Boolean internalBarometer, Boolean internalPortalSDFSensitive, Boolean publicViewers, Boolean publicBarometer, Boolean sdfPublic, Boolean naturaOnlineList, Boolean productsCreated, Boolean jediDimensionCreated)
        {
            try
            {
                List<ReleaseVisibility> releaseVisibility = await _releaseContext.Set<ReleaseVisibility>().AsNoTracking().ToListAsync();
                releaseVisibility.AddRange(await _releaseLegacyContext.Set<ReleaseVisibility>().AsNoTracking().ToListAsync());
                #region filters
                if (initialValidation)
                    releaseVisibility = releaseVisibility.Where(w => w.InitialValidation == true).ToList();
                if (internalViewers)
                    releaseVisibility = releaseVisibility.Where(w => w.InternalViewers == true).ToList();
                if (internalBarometer)
                    releaseVisibility = releaseVisibility.Where(w => w.InternalBarometer == true).ToList();
                if (internalPortalSDFSensitive)
                    releaseVisibility = releaseVisibility.Where(w => w.InternalPortalSDFSensitive == true).ToList();
                if (publicViewers)
                    releaseVisibility = releaseVisibility.Where(w => w.PublicViewers == true).ToList();
                if (publicBarometer)
                    releaseVisibility = releaseVisibility.Where(w => w.PublicBarometer == true).ToList();
                if (sdfPublic)
                    releaseVisibility = releaseVisibility.Where(w => w.SDFPublic == true).ToList();
                if (naturaOnlineList)
                    releaseVisibility = releaseVisibility.Where(w => w.NaturaOnlineList == true).ToList();
                if (productsCreated)
                    releaseVisibility = releaseVisibility.Where(w => w.ProductsCreated == true).ToList();
                if (jediDimensionCreated)
                    releaseVisibility = releaseVisibility.Where(w => w.JediDimensionCreated == true).ToList();
                #endregion
                List<long> releaseVisibilityIDs = releaseVisibility.Select(s => s.ReleaseID).ToList();

                List<Releases> releases = await _releaseContext.Set<Releases>()
                    .Where(w => w.Final == true && releaseVisibilityIDs.Contains(w.ID))
                    .AsNoTracking()
                    .ToListAsync();
                releases.AddRange(await _releaseLegacyContext.Set<Releases>()
                    .Where(w => w.Final == true && releaseVisibilityIDs.Contains(w.ID))
                    .AsNoTracking()
                    .ToListAsync());
                List<ReleasesCatalog> result = new();
                foreach (Releases c in releases)
                {
                    ReleasesCatalog temp = new ReleasesCatalog
                    {
                        ReleaseId = c.ID,
                        ReleaseName = c.Title,
                        ReleaseDate = c.CreateDate,
                        SensitiveMDB = "https://n2kportal.eea.europa.eu/n2kportal/mdbofficial/" + c.Title + "/Natura2000OfficialDescriptive.mdb",
                        PublicMDB = releaseVisibility.Where(w => w.ReleaseID == c.ID).Select(s => s.PublicMDB).FirstOrDefault(),
                        SHP = releaseVisibility.Where(w => w.ReleaseID == c.ID).Select(s => s.SHP).FirstOrDefault()
                    };
                    result.Add(temp);
                }
                return result;
            }
            catch (Exception ex)
            {
                await SystemLog.WriteAsync(SystemLog.errorLevel.Error, ex, "InfoService - GetOfficialReleases", "", _dataContext.Database.GetConnectionString());
                throw;
            }
        }

        public async Task<List<SitesParametered>> GetParameteredSites(long? releaseId, string? siteType, string? country, string? bioregion, string? site, string? habitat, string? species, Boolean? sensitive)
        {
            try
            {
                if (releaseId == null)
                {
                    List<Releases> releases = await _releaseContext.Set<Releases>().AsNoTracking().ToListAsync();
                    releases.AddRange(await _releaseLegacyContext.Set<Releases>().AsNoTracking().ToListAsync());

                    releaseId = releases.OrderByDescending(o => o.CreateDate).Select(s => s.ID).FirstOrDefault();
                }

                SqlParameter param1 = new("@releaseId", releaseId);
                List<SitesParameteredExtended> result = new();
                if (releaseId < 100)
                    result = await _releaseLegacyContext.Set<SitesParameteredExtended>().FromSqlRaw($"exec dbo.GetParameteredSites @releaseId", param1).AsNoTracking().ToListAsync();
                else
                    result = await _releaseContext.Set<SitesParameteredExtended>().FromSqlRaw($"exec dbo.GetParameteredSites @releaseId", param1).AsNoTracking().ToListAsync();

                if (siteType != null)
                {
                    result = result.Where(w => (w.SiteTypeCode != null && siteType.ToLower().Contains(w.SiteTypeCode.ToLower()))).ToList();
                }
                if (country != null)
                {
                    result = result.Where(w => country.ToLower().Contains(w.SiteCode!.ToLower()[..2])).ToList();
                }
                if (bioregion != null)
                {
                    List<string?> bioRegionTypes = await _dataContext.Set<BioRegionTypes>().Where(w => bioregion.Contains(w.BioRegionShortCode!)).Select(s => s.RefBioGeoName).ToListAsync();
                    if (bioRegionTypes.Any())
                        result = result.Where(w => bioRegionTypes.Contains(w.BioRegion)).ToList();
                }
                if (site != null)
                {
                    result = result.Where(w => w.SiteCode!.ToLower().Contains(site.ToLower())
                        || w.SiteName!.ToLower().Contains(site.ToLower())).ToList();
                }
                if (habitat != null)
                {
                    result = result.Where(w => (w.HABITATCODE != null && w.HABITATCODE.ToLower().Contains(habitat.ToLower()))
                        || (w.HABITATNAME != null && w.HABITATNAME.ToLower().Contains(habitat.ToLower()))).ToList();
                }
                if (species != null)
                {
                    result = result.Where(w => (w.SPECIESCODE != null && w.SPECIESCODE.ToLower().Contains(species.ToLower()))
                        || (w.SPECIESNAME != null && w.SPECIESNAME.ToLower().Contains(species.ToLower()))).ToList();
                }
                if (sensitive != null && sensitive == true)
                {
                    result = result.Where(w => w.IsSensitive != null && w.IsSensitive == true).ToList();
                }

                List<SitesParametered> resultFinal = result.Select(c => new SitesParametered
                {
                    SiteCode = c.SiteCode,
                    SiteName = c.SiteName,
                    SiteTypeCode = c.SiteTypeCode,
                    SiteArea = c.SiteArea,
                    HabitatsNumber = c.HabitatsNumber,
                    SpeciesNumber = c.SpeciesNumber,
                    IsSensitive = c.IsSensitive == null ? false : c.IsSensitive
                }).ToList();

                return resultFinal.DistinctBy(d => d.SiteCode).ToList();
            }
            catch (Exception ex)
            {
                await SystemLog.WriteAsync(SystemLog.errorLevel.Error, ex, "InfoService - GetParameteredSites", "", _dataContext.Database.GetConnectionString());
                throw;
            }
        }

        public async Task<List<HabitatsParametered>> GetParameteredHabitats(long? releaseId, string? habitatGroup, string? country, string? bioregion, string? habitat)
        {
            try
            {
                if (releaseId == null)
                {
                    List<Releases> releases = await _releaseContext.Set<Releases>().AsNoTracking().ToListAsync();
                    releases.AddRange(await _releaseLegacyContext.Set<Releases>().AsNoTracking().ToListAsync());

                    releaseId = releases.OrderByDescending(o => o.CreateDate).Select(s => s.ID).FirstOrDefault();
                }

                SqlParameter param1 = new("@releaseId", releaseId);
                List<HabitatsParameteredExtended> result = new();
                if (releaseId < 100)
                    result = await _releaseLegacyContext.Set<HabitatsParameteredExtended>().FromSqlRaw($"exec dbo.GetParameteredHabitats @releaseId", param1).AsNoTracking().ToListAsync();
                else
                    result = await _releaseContext.Set<HabitatsParameteredExtended>().FromSqlRaw($"exec dbo.GetParameteredHabitats @releaseId", param1).AsNoTracking().ToListAsync();

                if (habitatGroup != null)
                {
                    result = result.Where(w => w.HabitatCode != null && w.HabitatCode[0].ToString() == habitatGroup).ToList();
                }
                if (country != null)
                {
                    result = result.Where(w => country.ToLower().Contains(w.Country!.ToLower())).ToList();
                }
                if (bioregion != null)
                {
                    List<string?> bioRegionTypes = await _dataContext.Set<BioRegionTypes>().Where(w => bioregion.Contains(w.BioRegionShortCode!)).Select(s => s.RefBioGeoName).ToListAsync();
                    if (bioRegionTypes.Any())
                        result = result.Where(w => bioRegionTypes.Contains(w.BioRegion)).ToList();
                }
                if (habitat != null)
                {
                    result = result.Where(w => (w.HabitatCode != null && w.HabitatCode.ToLower().Contains(habitat.ToLower()))
                        || (w.HabitatName != null && w.HabitatName.ToLower().Contains(habitat.ToLower()))).ToList();
                }

                result = result.DistinctBy(d => new { d.HabitatCode, d.Country }).ToList();

                List<HabitatsParametered> resultFinal = new List<HabitatsParametered>();

                foreach (HabitatsParameteredExtended c in result)
                {
                    int sitesNumber = result.Where(w => w.HabitatCode == c.HabitatCode).Sum(s => Convert.ToInt32(s.SitesNumber));
                    resultFinal.Add(new HabitatsParametered
                    {
                        HabitatCode = c.HabitatCode,
                        HabitatName = c.HabitatName,
                        HabitatImageUrl = c.HabitatImageUrl,
                        SitesNumber = sitesNumber
                    });
                }

                return resultFinal.DistinctBy(d => d.HabitatCode).ToList();
            }
            catch (Exception ex)
            {
                await SystemLog.WriteAsync(SystemLog.errorLevel.Error, ex, "InfoService - GetParameteredHabitats", "", _dataContext.Database.GetConnectionString());
                throw;
            }
        }

        public async Task<List<SpeciesParametered>> GetParameteredSpecies(long? releaseId, string? speciesGroup, string? country, string? bioregion, string? species, Boolean? sensitive)
        {
            try
            {
                if (releaseId == null)
                {
                    List<Releases> releases = await _releaseContext.Set<Releases>().AsNoTracking().ToListAsync();
                    releases.AddRange(await _releaseLegacyContext.Set<Releases>().AsNoTracking().ToListAsync());

                    releaseId = releases.OrderByDescending(o => o.CreateDate).Select(s => s.ID).FirstOrDefault();
                }

                SqlParameter param1 = new("@releaseId", releaseId);
                List<SpeciesParameteredExtended> result = new();
                if (releaseId < 100)
                    result = await _releaseLegacyContext.Set<SpeciesParameteredExtended>().FromSqlRaw($"exec dbo.GetParameteredSpecies @releaseId", param1).AsNoTracking().ToListAsync();
                else
                    result = await _releaseContext.Set<SpeciesParameteredExtended>().FromSqlRaw($"exec dbo.GetParameteredSpecies @releaseId", param1).AsNoTracking().ToListAsync();

                if (speciesGroup != null)
                {
                    result = result.Where(w => w.SpeciesGroupCode != null && w.SpeciesGroupCode.ToLower() == speciesGroup.ToLower()).ToList();
                }
                if (country != null)
                {
                    result = result.Where(w => country.ToLower().Contains(w.Country!.ToLower())).ToList();
                }
                if (bioregion != null)
                {
                    List<string?> bioRegionTypes = await _dataContext.Set<BioRegionTypes>().Where(w => bioregion.Contains(w.BioRegionShortCode!)).Select(s => s.RefBioGeoName).ToListAsync();
                    if (bioRegionTypes.Any())
                        result = result.Where(w => bioRegionTypes.Contains(w.BioRegion)).ToList();
                }
                if (species != null)
                {
                    result = result.Where(w => (w.SpeciesCode != null && w.SpeciesCode.ToLower().Contains(species.ToLower()))
                        || (w.SpeciesName != null && w.SpeciesName.ToLower().Contains(species.ToLower()))).ToList();
                }
                if (sensitive != null && sensitive == true)
                {
                    result = result.Where(w => w.IsSensitive != null && w.IsSensitive == true).ToList();
                }

                result = result.DistinctBy(d => new { d.SpeciesCode, d.Country }).ToList();

                List<SpeciesParametered> resultFinal = new List<SpeciesParametered>();

                foreach (SpeciesParameteredExtended c in result)
                {
                    int sitesNumber = result.Where(w => w.SpeciesCode == c.SpeciesCode).Sum(s => Convert.ToInt32(s.SitesNumber));
                    int sitesNumberSensitive = result.Where(w => w.SpeciesCode == c.SpeciesCode).Sum(s => Convert.ToInt32(s.SitesNumberSensitive));
                    resultFinal.Add(new SpeciesParametered
                    {
                        SpeciesCode = c.SpeciesCode,
                        SpeciesName = c.SpeciesName,
                        SpeciesScientificName = c.SpeciesScientificName,
                        SpeciesGroupCode = c.SpeciesGroupCode,
                        SpeciesEunisId = c.SpeciesEunisId,
                        SpeciesImageUrl = c.SpeciesImageUrl,
                        IsSensitive = c.IsSensitive == null ? false : c.IsSensitive,
                        SitesNumber = sitesNumber,
                        SitesNumberSensitive = sitesNumberSensitive
                    });
                }

                return resultFinal.DistinctBy(d => d.SpeciesCode).ToList();
            }
            catch (Exception ex)
            {
                await SystemLog.WriteAsync(SystemLog.errorLevel.Error, ex, "InfoService - GetParameteredSpecies", "", _dataContext.Database.GetConnectionString());
                throw;
            }
        }

        public async Task<ReleaseCounters> GetLatestReleaseCounters()
        {
            try
            {
                List<long> releaseVisibilityIDs = await _releaseContext.Set<ReleaseVisibility>().Where(w => w.InternalPortalSDFSensitive == true).Select(s => s.ReleaseID).ToListAsync();
                releaseVisibilityIDs.AddRange(await _releaseLegacyContext.Set<ReleaseVisibility>().Where(w => w.InternalPortalSDFSensitive == true).Select(s => s.ReleaseID).ToListAsync());

                List<Releases> releases = await _releaseContext.Set<Releases>().AsNoTracking().ToListAsync();
                releases.AddRange(await _releaseLegacyContext.Set<Releases>().AsNoTracking().ToListAsync());

                Releases release = releases.Where(w => w.Final == true && releaseVisibilityIDs.Contains(w.ID)).OrderByDescending(o => o.CreateDate).FirstOrDefault()!;

                List<string> sites = [];
                List<string> habitats = [];
                List<string> species = [];
                if (release.ID < 100)
                {
                    //List<NATURA2000SITES> sites = await _releaseLegacyContext.Set<NATURA2000SITES>().Where(w => w.ReleaseId == release.ID).AsNoTracking().ToListAsync();
                    sites = await _releaseLegacyContext.Set<NATURA2000SITES>().Where(w => w.ReleaseId == release.ID).Select(s => s.SITECODE.ToUpper()).AsNoTracking().ToListAsync();

                    //List<HABITATS> habitats = await _releaseLegacyContext.Set<HABITATS>().Where(w => w.ReleaseId == release.ID).AsNoTracking().ToListAsync();
                    habitats = await _releaseLegacyContext.Set<HABITATS>().Where(w => w.ReleaseId == release.ID).Select(s => s.HABITATCODE!.ToUpper()).AsNoTracking().ToListAsync();

                    //List<SPECIES> species = await _releaseLegacyContext.Set<SPECIES>().Where(w => w.ReleaseId == release.ID).AsNoTracking().ToListAsync();
                    species = await _releaseLegacyContext.Set<SPECIES>().Where(w => w.ReleaseId == release.ID).Select(s => s.SPECIESCODE!.ToUpper()).AsNoTracking().ToListAsync();
                }
                else
                {
                    //List<NATURA2000SITES> sites = await _releaseContext.Set<Natura2000Sites>().Where(w => w.ReleaseId == release.ID).AsNoTracking().ToListAsync();
                    sites = await _releaseContext.Set<Natura2000Sites>().Where(w => w.releaseId == release.ID).Select(s => s.F_1_2_site_code.ToUpper()).AsNoTracking().ToListAsync();

                    //List<HABITATS> habitats = await _releaseContext.Set<Habitats>().Where(w => w.ReleaseId == release.ID).AsNoTracking().ToListAsync();
                    habitats = await _releaseContext.Set<Habitats>().Where(w => w.releaseId == release.ID).Select(s => s.F_3_1_1_habitat_code!.ToUpper()).AsNoTracking().ToListAsync();

                    //List<SPECIES> species = await _releaseContext.Set<Species>().Where(w => w.ReleaseId == release.ID).AsNoTracking().ToListAsync();
                    species = await _releaseContext.Set<Species>().Where(w => w.releaseId == release.ID).Select(s => s.F_3_2_2_species_code!.ToUpper()).AsNoTracking().ToListAsync();
                }

                ReleaseCounters result = new()
                {
                    SitesNumber = sites.Distinct().Count(),
                    HabitatsNumber = habitats.Distinct().Count(),
                    SpeciesNumber = species.Distinct().Count(),
                    ReleaseDate = release.CreateDate
                };

                return result;
            }
            catch (Exception ex)
            {
                await SystemLog.WriteAsync(SystemLog.errorLevel.Error, ex, "InfoService - GetLatestReleaseCounters", "", _dataContext.Database.GetConnectionString());
                throw;
            }
        }

        public async Task<List<CountrySubmissions>> GetSubmissions()
        {
            try
            {
                List<CountrySubmissions> result = new List<CountrySubmissions> { };

                List<CountrySubmissionsDB> submissionsdb = await _releaseContext.Set<CountrySubmissionsDB>().FromSqlRaw($"exec dbo.GetCountrySubmissions").AsNoTracking().ToListAsync();
                submissionsdb.AddRange(await _releaseLegacyContext.Set<CountrySubmissionsDB>().FromSqlRaw($"exec dbo.GetCountrySubmissions").AsNoTracking().ToListAsync());

                foreach (var submission in submissionsdb)
                {
                    if (result.Any(s => s.CountryCode == submission.CountryCode))
                    {
                        result.FirstOrDefault(s => s.CountryCode == submission.CountryCode)!.Submissions!.Add(
                            new Submission
                            {
                                ImportDate = submission.ImportDate,
                                VersionID = submission.VersionID,
                            }
                            );
                    }
                    else
                    {
                        List<Submission> _subList = new List<Submission>();
                        _subList.Add(new Submission
                        {
                            ImportDate = submission.ImportDate,
                            VersionID = submission.VersionID,
                        }
                        );
                        CountrySubmissions cSub = new CountrySubmissions
                        {
                            CountryCode = submission.CountryCode,
                            Submissions = _subList
                        };
                        result.Add(cSub);
                    }
                }


                return result;
            }
            catch (Exception ex)
            {
                await SystemLog.WriteAsync(SystemLog.errorLevel.Error, ex, "InfoService - GetSubmissions", "", _dataContext.Database.GetConnectionString());
                throw;
            }

        }
    }
}