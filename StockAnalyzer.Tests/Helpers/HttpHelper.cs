using System.Net;
using System.Text;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.VisualBasic;
using Microsoft.VisualStudio.TestPlatform.CommunicationUtilities;
using Org.BouncyCastle.Asn1.Ocsp;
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

    public class ManyTickers : HttpMessageHandler
    {
        private Dictionary<string, HttpResponseMessage> responses {get;set;} = new Dictionary<string, HttpResponseMessage>();
        public ManyTickers(Dictionary<string, HttpResponseMessage> placeHolder)
        {
            responses = placeHolder;
        }
        protected override Task<HttpResponseMessage> SendAsync (HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = request.RequestUri!.ToString();
            foreach(var data in responses)
            {
                if(url.Contains($"symbol={data.Key}", StringComparison.OrdinalIgnoreCase))
                {
                    return Task.FromResult(data.Value);
                }
            }
            throw new Exception("couldnt find a response to return");
            
        }
    }
}