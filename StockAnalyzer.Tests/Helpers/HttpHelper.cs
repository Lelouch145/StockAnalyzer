using System.Net;
using System.Text;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.VisualBasic;
using StockAnalyzer.Api.Models;

namespace StockAnalyzer.Tests;

public class HttpHelper
{
    public static HttpClient httpClientHelper(string json)
    {

        
        HttpResponseMessage fakeData = new HttpResponseMessage(HttpStatusCode.OK);
        fakeData.Content = new StringContent(json, Encoding.UTF8, "application/json");

        FakeHttpMessageHandler handler = new FakeHttpMessageHandler(fakeData);
        HttpClient client = new HttpClient(handler);

        return client;
    }

    public class FakeHttpHandler : HttpMessageHandler
    {

        private HttpResponseMessage message {get; set;} = new HttpResponseMessage();

        public FakeHttpHandler(HttpResponseMessage placeHolder)
        {
            message = placeHolder;
        }
    
        public int CallCount {get;private set;}
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CallCount ++;

            return Task.FromResult(message);
            
        }
    }
}