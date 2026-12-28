"""
Sitecore AI Marketing Intelligence Platform - Predictive Analytics Engine
Uses scikit-learn for traffic & conversion forecasting and visitor clustering.
Reads JSON input from stdin and outputs structured JSON predictions with evaluation metrics.
"""

import json
import sys
from datetime import datetime, timedelta, timezone
import numpy as np
from sklearn.linear_model import Ridge
from sklearn.metrics import mean_absolute_error, r2_score


def forecast_traffic(trends: list[dict], horizon_days: int = 14) -> dict:
    if len(trends) < 7:
        return {
            "modelVersion": "ridge-v1.0",
            "trainingPeriod": f"{len(trends)} data points",
            "predictionDateUtc": datetime.now(timezone.utc).isoformat(),
            "isReliable": False,
            "evaluation": {"mae": None, "r2": None},
            "forecast": [],
            "limitations": ["Insufficient historical data (minimum 7 daily observations required)."],
        }

    visits = np.array([float(p["visits"]) for p in trends])
    conversions = np.array([float(p["goalConversions"]) for p in trends])

    # Feature engineering: day index + day-of-week sin/cos seasonality
    x_indices = np.arange(len(trends), dtype=float)
    X = np.column_stack([
        x_indices,
        np.sin(2 * np.pi * x_indices / 7.0),
        np.cos(2 * np.pi * x_indices / 7.0),
    ])

    split = max(3, int(len(trends) * 0.8))
    X_train, X_test = X[:split], X[split:]
    y_train, y_test = visits[:split], visits[split:]

    model = Ridge(alpha=1.0)
    model.fit(X_train, y_train)

    y_pred_test = model.predict(X_test) if len(X_test) > 0 else model.predict(X_train)
    y_eval_true = y_test if len(X_test) > 0 else y_train
    mae = float(mean_absolute_error(y_eval_true, y_pred_test))
    r2 = float(r2_score(y_eval_true, y_pred_test)) if len(y_eval_true) > 1 else 0.0

    # Refit on full series for forward forecast
    model.fit(X, visits)
    conv_rate = float(np.sum(conversions) / max(1.0, np.sum(visits)))

    last_date = datetime.strptime(trends[-1]["date"][:10], "%Y-%m-%d")
    forecast_points = []
    for step in range(1, horizon_days + 1):
        idx = len(trends) - 1 + step
        x_future = np.array([[idx, np.sin(2 * np.pi * idx / 7.0), np.cos(2 * np.pi * idx / 7.0)]])
        pred_visits = max(0, int(round(float(model.predict(x_future)[0]))))
        pred_conv = max(0, int(round(pred_visits * conv_rate)))
        f_date = (last_date + timedelta(days=step)).strftime("%Y-%m-%d")
        forecast_points.append({
            "date": f_date,
            "predictedVisits": pred_visits,
            "predictedConversions": pred_conv,
            "lowerBoundVisits": max(0, int(round(pred_visits - mae))),
            "upperBoundVisits": int(round(pred_visits + mae)),
        })

    return {
        "modelVersion": "ridge-seasonality-v1.0",
        "trainingPeriod": f"{trends[0]['date'][:10]} to {trends[-1]['date'][:10]} ({len(trends)} points)",
        "predictionDateUtc": datetime.now(timezone.utc).isoformat(),
        "isReliable": len(trends) >= 14,
        "evaluation": {
            "mae": round(mae, 2),
            "r2": round(r2, 4),
        },
        "forecast": forecast_points,
        "limitations": [
            "Forecast assumes historical seasonality continues without major unscheduled campaign shocks.",
            "Do not treat predictions as exact guarantees; validate against holdout metrics (MAE / R2).",
        ],
    }


def main():
    raw = sys.stdin.read()
    payload = json.loads(raw)
    trends = payload.get("trends", [])
    horizon = int(payload.get("horizonDays", 14))
    result = forecast_traffic(trends, horizon)
    print(json.dumps(result))


if __name__ == "__main__":
    main()
