FROM python:3.13-slim

WORKDIR /app
COPY requirements.txt .
RUN pip install --no-cache-dir -r requirements.txt
COPY load_synthea.py .

ENTRYPOINT ["python", "load_synthea.py"]
CMD ["--csv-dir", "/data/csv"]
