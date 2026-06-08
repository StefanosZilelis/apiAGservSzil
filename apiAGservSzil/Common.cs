using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace apiAGservSzil.Common
{
    //struct to store basic call info for cashing
    public class DashboardCacheItem
    {
        public string url { get; set; }//url with params
        public string Result { get; set; }//results given
        public DateTime Timestamp { get; set; }//when it happens
    }
    //the object do the cashing, needs to be static to be single instance for all calls, reset when server or app resets
    //if memory demands become high can be altered to use nosql, sql or file
    public static class DashboardCache
    {
        //the call items list
        public static List<DashboardCacheItem> dashboardCacheItem = new List<DashboardCacheItem> { };
        static DashboardCache()
        {
            //just a starting fake call, if cashe is monitored then indicates startup and then cache self clean
            try
            {
                DashboardCacheItem item = new DashboardCacheItem { url = "demo", Result = "good", Timestamp = DateTime.UtcNow };
                dashboardCacheItem.Add(item);
            }
            catch { }
        }
        //search if call has been done within the latest X minutes
        //also rolls 1/1000 for a self cleanup
        public static Boolean urlExists(string url, int minutes = 5)
        {
            try
            {
                Random rnd = new Random();
                if (rnd.Next(1000) == 0) SelfCleanup(minutes * 10);
                return (dashboardCacheItem.Count(x => x.url == url) > 0
                && DateTime.UtcNow - dashboardCacheItem.Where(x => x.url == url).FirstOrDefault().Timestamp
                < TimeSpan.FromMinutes(minutes));
            }
            catch { }
            return false;
        }
        //returns a url item
        public static DashboardCacheItem GetItem(string url)
        {
            try
            {
                return dashboardCacheItem.Where(x => x.url == url).FirstOrDefault();
            }
            catch { }
            return null;
        }
        //adds a url item
        public static void additem(string url, string Result)
        {
            try
            {
                if (dashboardCacheItem.Count(x => x.url == url) > 0)
                {
                    dashboardCacheItem.Remove(dashboardCacheItem.Where(x => x.url == url).FirstOrDefault());
                }
                DashboardCacheItem item = new DashboardCacheItem { url = url, Result = Result, Timestamp = DateTime.UtcNow };
                dashboardCacheItem.Add(item);
            }
            catch { }
        }
        //deletes older entries to save memory
        public static void SelfCleanup(int minutes = 60)
        {
            try
            {
                dashboardCacheItem.RemoveAll(x => DateTime.UtcNow - x.Timestamp > TimeSpan.FromMinutes(minutes));
            }
            catch { }
        }
    }
    //the object stores all errors in a single aggregation api service call, returns them and validates retry worth
    public class ErrorController
    {
        //to store all code-calls errors of a set of calls
        private List<Exception> exceptions = new List<Exception> { };
        //keywords worth retry
        private readonly List<string> worthRetry = new List<string>
        {
            "timeout"
            ,"timed out"
            ,"connection"
            ,"reset"
            ,"refused"
            ,"unreachable"
            ,"429"
            ,"rate limit"
            ,"too many requests"
            ,"throttled"
            ,"500"
            ,"internal server error"
            ,"502"
            ,"bad gateway'"
            ,"503"
            ,"service unavailable"
            ,"504"
            ,"gateway timeout"
        };
        public ErrorController() { }
        //usefull when retry
        public void ClearAllExceptions()
        {
            try
            {
                exceptions.RemoveAll(x => x.GetType() == x.GetType());
            }
            catch { }
        }
        //to keep track of all exceptions (outer and all inner levels of services)
        public void AddException(Exception ex)
        {
            try
            {
                exceptions.Add(ex);
            }
            catch { }
        }
        //checks the last exception if worth retry
        public bool LastExceptionHasRetry()
        {
            try
            {
                Exception ex = exceptions.LastOrDefault();
                if (ex != null)
                {
                    string msg = ex.Message;
                    bool shouldRetry = worthRetry.Any(word => msg.Contains(word, StringComparison.OrdinalIgnoreCase));
                    return shouldRetry;
                }
            }
            catch { }
            return false;
        }
        //returns all exceptions occured during code and api calls in a single aggregation api service call
        public string ReturnExceptions()
        {
            string result = "";
            try
            {
                result = string.Join(" ", exceptions.Select(x => x.Message.ToString()));
            }
            catch { }
            return result;
        }
        //returns an overall error state so far
        public Boolean HasErrors()
        {
            return exceptions.Count() > 0;
        }
        public void Dispose() { exceptions = null; }
    }
    //struct to hold monitor information
    public class MonitorSession
    {
        public string ApiName { get; set; }//api
        public long Count { get; set; }//calls count
        public int MinMs { get; set; }//minimum execution ms
        public int MaxMs { get; set; }//maximum execution ms
        public double AvgMs { get; set; }//average ms all executions
        public int Successes { get; set; }//run success
        public int Failures { get; set; }//run failed
        public int CacheCount { get; set; }//run failed
        public DateTime Timestamp { get; set; }//last recording
    }
    //object monitor for all apis, needs to be static to be single instance for all calls, reset when server or app resets
    public static class ApiMonitor
    {
        public static List<MonitorSession> MonitorSessions = new List<MonitorSession> { };
        static ApiMonitor() { }
        public static void Register(string ApiName, long ms, Boolean hasErrors, Boolean isCache)
        {
            int exists = (MonitorSessions.Count(x => x.ApiName == ApiName));
            if (exists < 0 || exists > 1) //corrupt so normalize
            {
                MonitorSessions.RemoveAll(x => x.ApiName == ApiName);
                exists = 0;
            }
            if (exists == 1)
            {
                MonitorSession monses = MonitorSessions.Where(x => x.ApiName == ApiName).FirstOrDefault();
                monses.Count += 1;
                monses.MinMs = (ms < monses.MinMs) ? (int)ms : monses.MinMs;
                monses.MaxMs = (ms > monses.MaxMs) ? (int)ms : monses.MaxMs;
                monses.AvgMs = (((double)monses.AvgMs * ((double)monses.Count - (double)1)) + (double)ms) / (double)monses.Count;
                monses.Successes += hasErrors ? 0 : 1;
                monses.Failures += hasErrors ? 1 : 0;
                monses.CacheCount += isCache ? 1 : 0;
                monses.Timestamp = DateTime.UtcNow;
            }
            if (exists == 0)
            {
                MonitorSession monses = new MonitorSession();
                monses.ApiName = ApiName;
                monses.Count = 1;
                monses.MinMs = (int)ms;
                monses.MaxMs = (int)ms;
                monses.AvgMs = ms;
                monses.Successes = hasErrors ? 0 : 1;
                monses.Failures = hasErrors ? 1 : 0;
                monses.CacheCount = isCache ? 1 : 0;
                monses.Timestamp = DateTime.UtcNow;
                MonitorSessions.Add(monses);
            }
        }

    }
    //object to monitor calls
    public class RunMonitor
    {
        private Stopwatch sw = new Stopwatch();
        private ErrorController errorController;//needs reference of error controller to decide success or error counters
        public RunMonitor(ErrorController er) { errorController = er; }
        public void StartCall() //start timer
        {
            try
            {
                sw.Start();
            }
            catch { }
        }
        public void EndCall(string ApiName, Boolean isCache = false)//end timer and who is
        {
            try
            {
                sw.Stop();
                ApiMonitor.Register(ApiName, sw.ElapsedMilliseconds, errorController.HasErrors(), isCache);//log the ms
            }
            catch { }
        }
        public void Dispose() { sw = null; errorController = null; }

    }
}
