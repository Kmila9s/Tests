-- Ejerce: tabla de verdad de 4 entradas escrita con case sobre la concatenacion de entradas: detector de primos, BCD valido y conversion BCD a exceso-3.
library ieee;
use ieee.std_logic_1164.all;

entity sp_truth_table is
  port (
    w, x, y, z : in  std_logic;
    prime      : out std_logic;
    bcd_ok     : out std_logic;
    excess3    : out std_logic_vector(3 downto 0)
  );
end entity sp_truth_table;

architecture rtl of sp_truth_table is
  signal v : std_logic_vector(3 downto 0);
begin
  v <= w & x & y & z;

  process (all)
  begin
    prime   <= '0';
    bcd_ok  <= '1';
    excess3 <= "0000";
    case v is
      when "0000" => excess3 <= "0011";
      when "0001" => excess3 <= "0100";
      when "0010" => excess3 <= "0101"; prime <= '1';
      when "0011" => excess3 <= "0110"; prime <= '1';
      when "0100" => excess3 <= "0111";
      when "0101" => excess3 <= "1000"; prime <= '1';
      when "0110" => excess3 <= "1001";
      when "0111" => excess3 <= "1010"; prime <= '1';
      when "1000" => excess3 <= "1011";
      when "1001" => excess3 <= "1100";
      when "1011" => bcd_ok  <= '0';    prime <= '1';
      when "1101" => bcd_ok  <= '0';    prime <= '1';
      when others => bcd_ok  <= '0';
    end case;
  end process;
end architecture rtl;
