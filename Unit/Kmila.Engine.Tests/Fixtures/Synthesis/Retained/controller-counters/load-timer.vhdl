-- Ejerce: temporizador descendente de 12 bits con carga paralela, habilitacion, bandera de ocupado y pulso de fin.
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity cc_load_timer is
  port (
    clk     : in  std_logic;
    rst     : in  std_logic;
    load    : in  std_logic;
    en      : in  std_logic;
    value   : in  std_logic_vector(11 downto 0);
    running : out std_logic;
    done    : out std_logic;
    remain  : out std_logic_vector(11 downto 0)
  );
end entity cc_load_timer;

architecture rtl of cc_load_timer is
  signal cnt  : unsigned(11 downto 0) := (others => '0');
  signal busy : std_logic := '0';
begin
  process (clk)
  begin
    if rising_edge(clk) then
      done <= '0';
      if rst = '1' then
        cnt  <= (others => '0');
        busy <= '0';
      elsif load = '1' then
        cnt  <= unsigned(value);
        busy <= '1';
      elsif busy = '1' and en = '1' then
        if cnt = 0 then
          busy <= '0';
          done <= '1';
        else
          cnt <= cnt - 1;
        end if;
      end if;
    end if;
  end process;

  running <= busy;
  remain  <= std_logic_vector(cnt);
end architecture rtl;
