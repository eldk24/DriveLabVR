FROM python:3.12-slim
RUN pip install --no-cache-dir paho-mqtt==2.1.0
COPY sensor_pulso.py /srv/sensor_pulso.py
CMD ["python", "-u", "/srv/sensor_pulso.py"]
