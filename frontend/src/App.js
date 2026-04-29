import React, { Component } from 'react';
import QuoteForm from './components/QuoteForm';
import QuoteDashboard from './components/QuoteDashboard';
import './App.css';

class App extends Component {
  constructor(props) {
    super(props);
    this.state = {
      quoteResult: null,
      quoteRequest: null,
      loading: false,
      error: null
    };
  }

  handleQuoteReceived = (result, request) => {
    this.setState({ quoteResult: result, quoteRequest: request, error: null });
  }

  handleError = (err) => {
    this.setState({ error: err, quoteResult: null });
  }

  handleLoading = (loading) => {
    this.setState({ loading });
  }

  render() {
    const { quoteResult, quoteRequest, loading, error } = this.state;

    return (
      <div className="app-container">
        <div className="app-header">
          <h1>Risk-Based Premium Calculator</h1>
          <p>Get your personalised monthly insurance quote</p>
        </div>

        <div className="app-body">
          <div className="form-panel">
            <QuoteForm
              onQuoteReceived={this.handleQuoteReceived}
              onError={this.handleError}
              onLoading={this.handleLoading}
            />
          </div>

          {loading && (
            <div className="loading-panel">
              <p>Calculating your quote...</p>
            </div>
          )}

          {error && (
            <div className="error-panel">
              <strong>Error:</strong> {error}
            </div>
          )}

          {quoteResult && !loading && (
            <div className="dashboard-panel">
              <QuoteDashboard result={quoteResult} request={quoteRequest} />
            </div>
          )}
        </div>
      </div>
    );
  }
}

export default App;
