using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using apiAGservSzil.Common;

namespace apiAGservSzil.Services 
{
    //main service
    public class DashboardService
    {
        private readonly HttpClient _http;
        private readonly int Retries = 3;

        public DashboardService(HttpClient http)
        {
            _http = http;
        }

        public async Task<object> BuildDashboard(string city)
        {
            ErrorController erC = new ErrorController();
            RunMonitor rm = new RunMonitor(erC);
            for (int attempt = 1; attempt <= Retries; attempt++)
            {
                try
                {
//async             
                    rm.StartCall();
                    String res = "";
                    string Myurl = $"https://geocoding-api.open-meteo.com/v1/search?name=" + city.ToString();

                    if (DashboardCache.urlExists(Myurl))
                    {
                        DashboardCacheItem dashboardCacheItem = DashboardCache.GetItem(Myurl);
                        res = dashboardCacheItem.Result;
                        await Task.Delay(10);//typical, not to write 0
                        rm.EndCall("BuildDashboard", true);
                        return new { res };
                    }

                    //object for external calls
                    ExternalCalls ec = new ExternalCalls();
                    // Step 1: geocode city - this needs to finish because following calls will use its results
                    //so yes it is async with other dashboard calls but single thread for every individual call
                    var geoTask = await ec.GetCoordinates(city, erC);
                    //handle the common key needed
                    string[] geoLatLon = geoTask.ToString().Split(',');
                    geoLatLon[0] = geoLatLon[0].ToString().Replace("(", "").ToString().Replace(")", "");
                    geoLatLon[1] = geoLatLon[1].ToString().Replace("(", "").ToString().Replace(")", "");
                    double latitude = Convert.ToDouble(geoLatLon[0].ToString());
                    double longitude = Convert.ToDouble(geoLatLon[1].ToString());
//async + multithread
                    // Step 2: call weather API and continue
                    var weatherTask = ec.Weather(latitude, longitude, erC);
                    // Step 3: call city info and continue
                    var CityInfo = ec.CityInfo(latitude, longitude, erC);
                    // Step X: call X info and continue
                    //var X = ec.X(latitude, longitude);

                    //wait for all steps 2-X to finish - here steps 2-x run both async with other dashboard calls and multi thread between them
                    await Task.WhenAll(weatherTask, CityInfo);
                    // Step 4: combine all results
                    res = city + geoTask.ToString() + weatherTask.Result.ToString() + CityInfo.Result.ToString();
                    DashboardCache.additem(Myurl, res);
                    rm.EndCall("BuildDashboard");
                    return new
                    {
                        res
                    };
                }
                catch (Exception ex)//oups
                {
                    erC.AddException(ex);//record exception
                    if (attempt >= Retries || !erC.LastExceptionHasRetry())
                    {
                        rm.EndCall("BuildDashboard");
                        return (erC.ReturnExceptions());//reject retry by limit or worth
                    }
                    erC.ClearAllExceptions();//on retry, delete exception
                    await Task.Delay(1000 * attempt);//give it some time (a little more each retry) to the temp error so not consume retries in a waste
                }
                finally { rm.Dispose(); erC.Dispose(); }
            }
            return null;
        }
    }
    //service for doing all external api calls needed
    public class ExternalCalls
    {
        private readonly int Retries = 3;

        public ExternalCalls()
        {
        }
        public async Task<object> GetCoordinates(string city, ErrorController erC)
        {
            RunMonitor rm = new RunMonitor(erC);
            for (int attempt = 1; attempt <= Retries; attempt++)//3 retries max
            {
                try
                {
                    var _http = new HttpClient();
                    string Myurl = $"https://geocoding-api.open-meteo.com/v1/search?name=" + city.ToString();
                    rm.StartCall();
                    var json = await _http.GetStringAsync(Myurl);//actual call
                    rm.EndCall("GetCoordinates");
                    _http.Dispose();//cleanup
                    using var doc = JsonDocument.Parse(json);
                    {
                        json = null;//cleanup
                        var r = doc.RootElement.GetProperty("results")[0];//mandatory property need error if not found
                        JsonElement JsonElementField = new JsonElement();
                        return (//optional properties i can ignore error here (for lat-lon will catch just outside)
                            r.TryGetProperty("latitude", out JsonElementField) ? JsonElementField.ToString() : "",
                            r.TryGetProperty("longitude", out JsonElementField) ? JsonElementField.ToString() : ""
                            );
                    }//cleanup
                }
                catch (Exception ex)//oups
                {
                    erC.AddException(ex);//record exception
                    if (attempt >= Retries || !erC.LastExceptionHasRetry())
                    {
                        rm.EndCall("GetCoordinates");
                        return (erC.ReturnExceptions());//reject retry by limit or worth
                    }
                    erC.ClearAllExceptions();//on retry, delete exception
                    await Task.Delay(1000 * attempt);//give it some time (a little more each retry) to the temp error so not consume retries in a waste
                }
                finally { rm.Dispose(); erC.Dispose(); }
            }
            return null;
        }
        public async Task<object> Weather(double latitude, double longitude, ErrorController erC)
        {
            RunMonitor rm = new RunMonitor(erC);
            for (int attempt = 1; attempt <= Retries; attempt++)//3 retries max
            {
                try
                {
                    var _http = new HttpClient();
                    string Myurl = $"https://api.open-meteo.com/v1/forecast?latitude=" + latitude.ToString() + "&longitude=" + longitude.ToString() + "&current=temperature_2m";
                    rm.StartCall();
                    var json = await _http.GetStringAsync(Myurl);//actual call
                    rm.EndCall("GetWeather");
                    _http.Dispose();//cleanup
                    using var doc = JsonDocument.Parse(json);
                    {
                        json = null;//cleanup
                        var r = doc.RootElement.GetProperty("current");//mandatory property need error if not found
                        var r2 = doc.RootElement.GetProperty("current_units");//mandatory property need error if not found
                        JsonElement JsonElementField = new JsonElement();
                        return (//optional properties i can ignore error here 
                            r.TryGetProperty("temperature_2m", out JsonElementField) ? JsonElementField.ToString() : "",
                            r2.TryGetProperty("temperature_2m", out JsonElementField) ? JsonElementField.ToString() : ""
                            );
                    }//cleanup
                }
                catch (Exception ex)//oups
                {
                    erC.AddException(ex);//record exception
                    if (attempt >= Retries || !erC.LastExceptionHasRetry())
                    {
                        rm.EndCall("GetWeather");
                        return (erC.ReturnExceptions());//reject retry by limit or worth
                    }
                    erC.ClearAllExceptions();//on retry, delete exception
                    await Task.Delay(1000 * attempt);//give it some time (a little more each retry) to the temp error so not consume retries in a waste
                }
                finally { rm.Dispose(); erC.Dispose(); }
            }
            return null;
        }
        public async Task<object> CityInfo(double latitude, double longitude, ErrorController erC)
        {
            RunMonitor rm = new RunMonitor(erC);
            for (int attempt = 1; attempt <= Retries; attempt++)//3 retries max
            {
                try
                {
                    var _http = new HttpClient();
                    string Myurl = $"https://nominatim.openstreetmap.org/reverse?lat=" + latitude.ToString() + "&lon=" + longitude.ToString() + "&format=json";
                    _http.DefaultRequestHeaders.Add("User-Agent", "apiAGservSzil/1.0");//this call needs header
                    rm.StartCall();
                    var json = await _http.GetStringAsync(Myurl);//actual call
                    rm.EndCall("CityInfo");
                    _http.Dispose();//cleanup
                    using var doc = JsonDocument.Parse(json);
                    {
                        json = null;//cleanup
                        var r = doc.RootElement.GetProperty("address");//mandatory property need error if not found
                        JsonElement JsonElementField = new JsonElement();
                        return (//optional properties i can ignore error here 
                            r.TryGetProperty("city", out JsonElementField) ? JsonElementField.ToString() : "",
                            r.TryGetProperty("municipality", out JsonElementField) ? JsonElementField.ToString() : "",
                            r.TryGetProperty("state", out JsonElementField) ? JsonElementField.ToString() : "",
                            r.TryGetProperty("country", out JsonElementField) ? JsonElementField.ToString() : "",
                            r.TryGetProperty("country_code", out JsonElementField) ? JsonElementField.ToString() : ""
                            );
                    }//cleanup
                }
                catch (Exception ex)//oups
                {
                    erC.AddException(ex);//record exception
                    if (attempt >= Retries || !erC.LastExceptionHasRetry())
                    {
                        rm.EndCall("CityInfo");
                        return (erC.ReturnExceptions());//reject retry by limit or worth
                    }
                    erC.ClearAllExceptions();//on retry, delete exception
                    await Task.Delay(1000 * attempt);//give it some time (a little more each retry) to the temp error so not consume retries in a waste
                }
                finally { rm.Dispose(); erC.Dispose(); }
            }
            return null;
        }
    }
}
