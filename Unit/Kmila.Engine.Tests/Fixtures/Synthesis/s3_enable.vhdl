-- S3: rising_edge(clk) and en = '1' is a register with an enable: q keeps its value when en = '0'.
library ieee;
use ieee.std_logic_1164.all;

entity s3_enable is
  port (clk, en : in std_logic; d : in std_logic_vector(3 downto 0); q : out std_logic_vector(3 downto 0));
end entity;

architecture rtl of s3_enable is
begin
  process (clk)
  begin
    if rising_edge(clk) and en = '1' then
      q <= d;
    end if;
  end process;
end architecture;
